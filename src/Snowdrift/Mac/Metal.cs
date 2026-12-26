using System.Runtime.InteropServices;
using SkiaSharp;
using Snowdrift.Core;
using static Snowdrift.Mac.ObjC;

namespace Snowdrift.Mac;

/// <summary>Draws batches with Metal. A whole frame is one buffer and a handful of draws.</summary>
sealed unsafe class Metal : IGpu
{
    const string Shader = """
        #include <metal_stdlib>
        using namespace metal;
        struct V { packed_float2 p; packed_float2 t; uchar4 c; };
        struct P { float4 p [[position]]; float2 t; float4 c; };
        vertex P snowVertex(uint i [[vertex_id]], const device V *v [[buffer(0)]], constant float4 &k [[buffer(1)]]) {
            V a = v[i]; float4 c = float4(a.c).bgra / 255.0;
            P o; o.p = float4(a.p.x * k.x - 1, 1 - a.p.y * k.y, 0, 1); o.t = float2(a.t) * k.zw; o.c = float4(c.rgb * c.a, c.a); return o;
        }
        fragment float4 snowPixel(P i [[stage_in]], texture2d<float> atlas [[texture(0)]]) {
            constexpr sampler s(filter::linear); return atlas.sample(s, i.t) * i.c;
        }
        """;
    const int Turns = 3; // the graphics card may still read the last frames while the next is written

    readonly Atlas _atlas;
    public readonly nint Device;
    readonly nint _queue, _draw, _wipe, _corners;
    readonly nint[] _buffers = new nint[Turns];
    readonly int[] _room = new int[Turns];
    int _turn, _generation, _placed;
    nint _picture;
    public string Name { get; }

    public Metal(Atlas atlas)
    {
        _atlas = atlas;
        nint pool = objc_autoreleasePoolPush();
        try
        {
            Device = Pick();
            if (Device == 0) throw new NotSupportedException("This Mac has no Metal graphics.");
            Name = "Metal on " + Words(Device.Call("name"));
            _queue = Device.Call("newCommandQueue");
            nint problem = 0;
            nint library = Device.Call("newLibraryWithSource:options:error:", Text(Shader), 0, (nint)(&problem));
            if (library == 0) throw new InvalidOperationException("Metal: " + Words(problem.Call("localizedDescription")));
            _draw = Pipeline(library, true); _wipe = Pipeline(library, false);
            library.Call("release");
            fixed (ushort* c = Batch.Corners) _corners = Device.Call("newBufferWithBytes:length:options:", (nint)c, Batch.Corners.Length * 2, 0);
        }
        finally { objc_autoreleasePoolPop(pool); }
    }

    /// <summary>On Macs with two graphics cards, the one that saves power.</summary>
    static nint Pick()
    {
        nint all = MTLCopyAllDevices(), pick = 0;
        for (nint i = 0, n = all == 0 ? 0 : all.Call("count"); i < n && pick == 0; i++)
            if (all.Call("objectAtIndex:", i) is var d && (d.Call("isLowPower") & 0xFF) != 0) pick = d.Call("retain");
        if (all != 0) all.Call("release");
        return pick != 0 ? pick : MTLCreateSystemDefaultDevice();
    }

    nint Pipeline(nint library, bool blend)
    {
        nint d = Class("MTLRenderPipelineDescriptor").Call("new"), problem = 0;
        nint v = library.Call("newFunctionWithName:", Text("snowVertex")), f = library.Call("newFunctionWithName:", Text("snowPixel"));
        d.Call("setVertexFunction:", v); d.Call("setFragmentFunction:", f);
        nint c = d.Call("colorAttachments").Call("objectAtIndexedSubscript:", 0);
        c.Call("setPixelFormat:", 80); // BGRA, 8 bits each
        if (blend)
        {
            c.Call("setBlendingEnabled:", 1);
            c.Call("setSourceRGBBlendFactor:", 1); c.Call("setSourceAlphaBlendFactor:", 1); // one
            c.Call("setDestinationRGBBlendFactor:", 5); c.Call("setDestinationAlphaBlendFactor:", 5); // one minus source alpha
        }
        nint p = Device.Call("newRenderPipelineStateWithDescriptor:error:", d, (nint)(&problem));
        v.Call("release"); f.Call("release"); d.Call("release");
        return p != 0 ? p : throw new InvalidOperationException("Metal: " + Words(problem.Call("localizedDescription")));
    }

    nint Texture(int w, int h, nint usage)
    {
        nint d = Class("MTLTextureDescriptor").Call("texture2DDescriptorWithPixelFormat:width:height:mipmapped:", 80, w, h, 0);
        d.Call("setUsage:", usage);
        return Device.Call("newTextureWithDescriptor:", d);
    }

    void SendAtlas()
    {
        nint at = _atlas.Pixels.GetPixels(); int row = _atlas.Pixels.RowBytes;
        if (_generation != _atlas.Generation)
        {
            if (_picture != 0) _picture.Call("release");
            _picture = Texture(Atlas.Width, _atlas.Height, 1);
            _picture.Replace(new(0, 0, 0, Atlas.Width, _atlas.Height, 1), at, row);
            (_generation, _placed) = (_atlas.Generation, _atlas.Placed.Count);
        }
        for (; _placed < _atlas.Placed.Count; _placed++)
        {
            var b = _atlas.Placed[_placed];
            _picture.Replace(new(b.X, b.Y, 0, b.W, b.H, 1), at + b.Y * row + b.X * 4, row);
        }
    }

    /// <summary>Draws into a texture, and puts it on the screen when it belongs to a window.</summary>
    public void Draw(Batch batch, nint texture, nint drawable, int width, int height, bool wait = false)
    {
        SendAtlas();
        nint commands = _queue.Call("commandBuffer"), pass = Class("MTLRenderPassDescriptor").Call("renderPassDescriptor");
        nint target = pass.Call("colorAttachments").Call("objectAtIndexedSubscript:", 0);
        target.Call("setTexture:", texture);
        target.Call("setLoadAction:", 2); // clear
        target.Call("setStoreAction:", 1);
        target.Call("setClearColor:", new MTLClear(0, 0, 0, 0));
        nint e = commands.Call("renderCommandEncoderWithDescriptor:", pass);
        if (batch.Quads > 0)
        {
            _turn = (_turn + 1) % Turns;
            if (_room[_turn] < batch.Quads)
            {
                if (_buffers[_turn] != 0) _buffers[_turn].Call("release");
                _room[_turn] = Math.Min(Batch.MaxQuads, Math.Max(2048, batch.Quads * 3 / 2));
                _buffers[_turn] = Device.Call("newBufferWithLength:options:", _room[_turn] * 4 * Vertex.Bytes, 0);
            }
            int bytes = batch.Quads * 4 * Vertex.Bytes;
            MemoryMarshal.AsBytes(batch.Vertices.AsSpan(0, batch.Quads * 4)).CopyTo(new Span<byte>((void*)_buffers[_turn].Call("contents"), bytes));
            float* k = stackalloc float[] { 2f / width, 2f / height, 1f / Atlas.Width, 1f / _atlas.Height };
            e.Call("setVertexBuffer:offset:atIndex:", _buffers[_turn], 0, 0);
            e.Call("setVertexBytes:length:atIndex:", (nint)k, 16, 1);
            e.Call("setFragmentTexture:atIndex:", _picture, 0);
            var all = new Box(0, 0, width, height);
            foreach (var part in batch.Parts)
            {
                var clip = part.Clip is { } b ? b.Cut(all) : all;
                if (clip.Empty) continue;
                e.Call("setRenderPipelineState:", part.Erase ? _wipe : _draw);
                e.Call("setScissorRect:", new MTLScissor(clip.X, clip.Y, clip.W, clip.H));
                e.Call("drawIndexedPrimitives:indexCount:indexType:indexBuffer:indexBufferOffset:", 3, part.Quads * 6, 0, _corners, part.FirstQuad * 12);
            }
        }
        e.Call("endEncoding");
        if (drawable != 0) commands.Call("presentDrawable:", drawable);
        if (wait && (Device.Call("hasUnifiedMemory") & 0xFF) == 0)
        {
            nint copy = commands.Call("blitCommandEncoder");
            copy.Call("synchronizeResource:", texture); copy.Call("endEncoding");
        }
        commands.Call("commit");
        if (wait) commands.Call("waitUntilCompleted");
    }

    public SKBitmap Shot(Batch batch, int width, int height)
    {
        nint pool = objc_autoreleasePoolPush();
        nint t = Texture(width, height, 4 | 1);
        Draw(batch, t, 0, width, height, true);
        var b = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        t.Read(b.GetPixels(), b.RowBytes, new(0, 0, 0, width, height, 1));
        t.Call("release");
        objc_autoreleasePoolPop(pool);
        return b;
    }

    public void Dispose()
    {
        foreach (nint o in (nint[])[.. _buffers, _picture, _corners, _draw, _wipe, _queue, Device]) if (o != 0) o.Call("release");
        Array.Clear(_buffers); _picture = 0;
    }
}
