using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;
using Snowdrift.Core;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using Box = Snowdrift.Core.Box;

namespace Snowdrift.Windows;

/// <summary>The graphics card, shared by all snow windows. A whole frame is one upload and a handful of draws.</summary>
sealed unsafe class D3D : IGpu
{
    const string Shader = """
        cbuffer Sizes : register(b0) { float4 k; };
        struct V { float2 p : POSITION; float2 t : TEXCOORD0; float4 c : COLOR0; };
        struct P { float4 p : SV_Position; float2 t : TEXCOORD0; float4 c : COLOR0; };
        P vsMain(V v) { P o; o.p = float4(v.p.x * k.x - 1, 1 - v.p.y * k.y, 0, 1); o.t = v.t * k.zw; o.c = float4(v.c.rgb * v.c.a, v.c.a); return o; }
        Texture2D atlas : register(t0);
        SamplerState even : register(s0);
        float4 psMain(P i) : SV_Target { return atlas.Sample(even, i.t) * i.c; }
        """;

    readonly Atlas _atlas;
    readonly List<IDisposable> _own = [];
    public readonly ID3D11Device Device;
    public readonly IDXGIFactory2 Factory;
    public readonly IDCompositionDevice Composition;
    readonly ID3D11DeviceContext _context;
    readonly ID3D11VertexShader _vs;
    readonly ID3D11PixelShader _ps;
    readonly ID3D11InputLayout _layout;
    readonly ID3D11Buffer _corners, _sizes;
    readonly ID3D11SamplerState _sampler;
    readonly ID3D11BlendState _blend, _wipe;
    readonly ID3D11RasterizerState _raster;
    ID3D11Buffer? _vertices;
    ID3D11Texture2D? _picture;
    ID3D11ShaderResourceView? _view;
    int _generation, _placed, _room;
    public string Name { get; }

    public D3D(Atlas atlas)
    {
        _atlas = atlas;
        try
        {
            FeatureLevel[] levels = [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0];
            var made = D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, levels, out ID3D11Device? device);
            // Virtual machines have no graphics card; Windows' own software one is still faster than ours.
            if (made.Failure) D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport, levels, out device).CheckError();
            Device = Own(device!);
            _context = Own(Device.ImmediateContext);
            using var dxgi = Device.QueryInterface<IDXGIDevice1>();
            dxgi.MaximumFrameLatency = 2; // shared by all screens, so one never waits for another
            using var adapter = dxgi.GetAdapter();
            Name = "Direct3D on " + adapter.Description.Description;
            Factory = Own(adapter.GetParent<IDXGIFactory2>());
            Composition = Own(DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi));

            byte[] vs = Compile("vsMain", "vs_4_0"), ps = Compile("psMain", "ps_4_0");
            _vs = Own(Device.CreateVertexShader(vs));
            _ps = Own(Device.CreatePixelShader(ps));
            _layout = Own(Device.CreateInputLayout(
            [
                new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
                new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 8, 0),
                new InputElementDescription("COLOR", 0, Format.B8G8R8A8_UNorm, 16, 0),
            ], vs));
            _corners = Own(Device.CreateBuffer(Batch.Corners, BindFlags.IndexBuffer, ResourceUsage.Immutable));
            _sizes = Own(Device.CreateBuffer(new BufferDescription(16, BindFlags.ConstantBuffer)));
            _sampler = Own(Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp)));
            _blend = Own(Device.CreateBlendState(new BlendDescription(Blend.One, Blend.InverseSourceAlpha)));
            _wipe = Own(Device.CreateBlendState(new BlendDescription(Blend.One, Blend.Zero)));
            _raster = Own(Device.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid) { ScissorEnable = true, DepthClipEnable = true }));
        }
        catch { Dispose(); throw; }
    }

    T Own<T>(T o) where T : IDisposable { _own.Add(o); return o; }

    [DllImport("d3dcompiler_47")]
    static extern int D3DCompile(byte[] source, nint length, nint name, nint defines, nint include, [MarshalAs(UnmanagedType.LPStr)] string entry,
        [MarshalAs(UnmanagedType.LPStr)] string target, uint flags, uint flags2, out nint code, out nint errors);

    static byte[] Compile(string entry, string target)
    {
        var text = Encoding.ASCII.GetBytes(Shader);
        int hr = D3DCompile(text, text.Length, 0, 0, 0, entry, target, 0, 0, out nint code, out nint errors);
        byte[] bytes = Take(code), problem = Take(errors);
        if (hr < 0 || bytes.Length == 0) throw new InvalidOperationException($"Shader {entry}: 0x{hr:X8} {Encoding.ASCII.GetString(problem).Trim('\0', '\n')}");
        return bytes;
    }

    /// <summary>Copies an ID3DBlob and lets it go.</summary>
    static byte[] Take(nint blob)
    {
        if (blob == 0) return [];
        nint* table = *(nint**)blob;
        nint at = ((delegate* unmanaged[Stdcall]<nint, nint>)table[3])(blob), size = ((delegate* unmanaged[Stdcall]<nint, nint>)table[4])(blob);
        var bytes = new Span<byte>((void*)at, (int)size).ToArray();
        ((delegate* unmanaged[Stdcall]<nint, uint>)table[2])(blob);
        return bytes;
    }

    void SendAtlas()
    {
        var pixels = _atlas.Pixels;
        if (_generation != _atlas.Generation)
        {
            _view?.Dispose(); _picture?.Dispose();
            _picture = Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, Atlas.Width, (uint)_atlas.Height, 1, 1, BindFlags.ShaderResource));
            _view = Device.CreateShaderResourceView(_picture);
            _context.UpdateSubresource(_picture, 0, null, pixels.GetPixels(), (uint)pixels.RowBytes, 0);
            (_generation, _placed) = (_atlas.Generation, _atlas.Placed.Count);
        }
        for (; _placed < _atlas.Placed.Count; _placed++)
        {
            var b = _atlas.Placed[_placed];
            _context.UpdateSubresource(_picture!, 0, new Vortice.Mathematics.Box(b.X, b.Y, 0, b.Right, b.Bottom, 1), pixels.GetPixels() + b.Y * pixels.RowBytes + b.X * 4, (uint)pixels.RowBytes, 0);
        }
    }

    public void Draw(Batch batch, ID3D11RenderTargetView target, int width, int height)
    {
        SendAtlas();
        var c = _context;
        c.OMSetRenderTargets(target);
        c.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
        if (batch.Quads == 0) return;
        if (_vertices == null || _room < batch.Quads)
        {
            _vertices?.Dispose();
            _room = Math.Min(Batch.MaxQuads, Math.Max(2048, batch.Quads * 3 / 2));
            _vertices = Device.CreateBuffer(new BufferDescription((uint)(_room * 4 * Vertex.Bytes), BindFlags.VertexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        }
        var map = c.Map(_vertices, 0, MapMode.WriteDiscard);
        MemoryMarshal.AsBytes(batch.Vertices.AsSpan(0, batch.Quads * 4)).CopyTo(new Span<byte>((void*)map.DataPointer, batch.Quads * 4 * Vertex.Bytes));
        c.Unmap(_vertices, 0);
        float* k = stackalloc float[] { 2f / width, 2f / height, 1f / Atlas.Width, 1f / _atlas.Height };
        c.UpdateSubresource(_sizes, 0, null, (nint)k, 16, 0);

        c.RSSetViewport(0, 0, width, height);
        c.RSSetState(_raster);
        c.IASetInputLayout(_layout);
        c.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        c.IASetVertexBuffer(0, _vertices, Vertex.Bytes, 0);
        c.IASetIndexBuffer(_corners, Format.R16_UInt, 0);
        c.VSSetShader(_vs);
        c.VSSetConstantBuffer(0, _sizes);
        c.PSSetShader(_ps);
        c.PSSetShaderResource(0, _view!);
        c.PSSetSampler(0, _sampler);
        var all = new Box(0, 0, width, height);
        foreach (var part in batch.Parts)
        {
            var clip = part.Clip is { } b ? b.Cut(all) : all;
            if (clip.Empty) continue;
            c.RSSetScissorRect(clip.X, clip.Y, clip.W, clip.H);
            c.OMSetBlendState(part.Erase ? _wipe : _blend);
            c.DrawIndexed((uint)part.Quads * 6, (uint)part.FirstQuad * 6, 0);
        }
    }

    public SKBitmap Shot(Batch batch, int width, int height)
    {
        using var picture = Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)width, (uint)height, 1, 1, BindFlags.RenderTarget));
        using var target = Device.CreateRenderTargetView(picture);
        using var copy = Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)width, (uint)height, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        Draw(batch, target, width, height);
        _context.CopyResource(copy, picture);
        var map = _context.Map(copy, 0, MapMode.Read);
        var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        for (int y = 0; y < height; y++)
            new Span<byte>((void*)(map.DataPointer + y * (nint)map.RowPitch), width * 4).CopyTo(new((void*)(result.GetPixels() + y * result.RowBytes), width * 4));
        _context.Unmap(copy, 0);
        return result;
    }

    /// <summary>Lets go of a window's picture before it's resized or closed.</summary>
    public void Forget() { _context.OMSetRenderTargets((ID3D11RenderTargetView?)null!); _context.Flush(); }

    public void Dispose()
    {
        _view?.Dispose(); _picture?.Dispose(); _vertices?.Dispose();
        _view = null; _picture = null; _vertices = null;
        for (int i = _own.Count - 1; i >= 0; i--) _own[i].Dispose();
        _own.Clear();
    }
}

/// <summary>Draws with the graphics card; Windows blends the result over the desktop.</summary>
sealed class GpuSnowWindow : SnowWindow
{
    readonly D3D _gpu;
    IDXGISwapChain1? _chain;
    ID3D11RenderTargetView? _target;
    IDCompositionTarget? _composition;
    IDCompositionVisual? _visual;

    public GpuSnowWindow(Box place, (int, int) corner, bool top, D3D gpu) : base(place, corner, top, gpu: true)
    {
        _gpu = gpu;
        try
        {
            _chain = gpu.Factory.CreateSwapChainForComposition(gpu.Device, new SwapChainDescription1
            {
                Width = (uint)place.W, Height = (uint)place.H, Format = Format.B8G8R8A8_UNorm, BufferCount = 2,
                BufferUsage = Usage.RenderTargetOutput, SampleDescription = new SampleDescription(1, 0),
                Scaling = Scaling.Stretch, SwapEffect = SwapEffect.FlipSequential, AlphaMode = AlphaMode.Premultiplied,
            });
            MakeTarget();
            gpu.Composition.CreateTargetForHwnd(Handle, true, out _composition).CheckError();
            _visual = gpu.Composition.CreateVisual();
            _visual.SetContent(_chain).CheckError();
            _composition!.SetRoot(_visual).CheckError();
            gpu.Composition.Commit().CheckError();
        }
        catch { Dispose(); throw; }
    }

    void MakeTarget()
    {
        using var buffer = _chain!.GetBuffer<ID3D11Texture2D>(0);
        _target = _gpu.Device.CreateRenderTargetView(buffer);
    }

    protected override void Resized()
    {
        _target?.Dispose(); _target = null;
        _gpu.Forget();
        _chain!.ResizeBuffers(2, (uint)Place.W, (uint)Place.H, Format.Unknown, SwapChainFlags.None).CheckError();
        MakeTarget();
    }

    public override void Draw(Batch batch)
    {
        _gpu.Draw(batch, _target!, Place.W, Place.H);
        _chain!.Present(0, PresentFlags.None).CheckError();
    }

    public override void Dispose()
    {
        _target?.Dispose(); _visual?.Dispose(); _composition?.Dispose(); _chain?.Dispose();
        _target = null; _visual = null; _composition = null; _chain = null;
        base.Dispose();
    }
}
