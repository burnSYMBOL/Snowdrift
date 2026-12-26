using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;
using Snowdrift.Core;

namespace Snowdrift.Linux;

/// <summary>Draws batches with plain OpenGL 2.1, which every Linux graphics driver has. The caller makes a context current first.</summary>
sealed unsafe class Gl : IDisposable
{
    const string Vertex_ = "#version 120\nattribute vec2 p; attribute vec2 t; attribute vec4 c; uniform vec4 k; varying vec2 uv; varying vec4 tint;\n" +
        "void main() { gl_Position = vec4(p.x * k.x - 1.0, 1.0 - p.y * k.y, 0.0, 1.0); uv = t * k.zw; tint = vec4(c.z * c.w, c.y * c.w, c.x * c.w, c.w); }";
    const string Pixel = "#version 120\nuniform sampler2D atlas; varying vec2 uv; varying vec4 tint;\nvoid main() { gl_FragColor = texture2D(atlas, uv) * tint; }";

    readonly Atlas _atlas;
    readonly uint _program, _vertices, _corners;
    readonly int _k;
    uint _picture;
    int _generation, _placed;
    public string Card { get; }

    readonly delegate* unmanaged<uint, void> _enable, _disable, _clear, _useProgram, _compile, _link, _enableArray, _deleteProgram;
    readonly delegate* unmanaged<uint, uint> _createShader;
    readonly delegate* unmanaged<uint> _createProgram, _getError;
    readonly delegate* unmanaged<uint, uint, void> _attach, _blend, _bindTexture, _bindBuffer;
    readonly delegate* unmanaged<int, int, int, int, void> _viewport, _scissor;
    readonly delegate* unmanaged<float, float, float, float, void> _clearColor;
    readonly delegate* unmanaged<uint, int, byte**, int*, void> _source;
    readonly delegate* unmanaged<uint, uint, int*, void> _shaderGet, _programGet;
    readonly delegate* unmanaged<uint, int, int*, byte*, void> _log;
    readonly delegate* unmanaged<uint, uint, byte*, void> _bindAttribute;
    readonly delegate* unmanaged<uint, byte*, int> _uniform;
    readonly delegate* unmanaged<int, float, float, float, float, void> _uniform4;
    readonly delegate* unmanaged<int, uint*, void> _genTextures, _genBuffers, _deleteTextures, _deleteBuffers;
    readonly delegate* unmanaged<uint, uint, int, void> _parameter;
    readonly delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void> _image;
    readonly delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void> _subImage;
    readonly delegate* unmanaged<uint, int, void> _pixelStore;
    readonly delegate* unmanaged<uint, nint, void*, uint, void> _bufferData;
    readonly delegate* unmanaged<uint, int, uint, byte, int, void*, void> _attribute;
    readonly delegate* unmanaged<uint, int, uint, void*, void> _drawElements;
    readonly delegate* unmanaged<uint, byte*> _string;
    readonly delegate* unmanaged<int, int, int, int, uint, uint, void*, void> _read;

    const uint Texture2D = 0xDE1, Arrays = 0x8892, Elements = 0x8893, Bgra = 0x80E1, Bytes = 0x1401, Float = 0x1406, Scissor = 0xC11, Blend = 0xBE2;

    public Gl(Atlas atlas, Func<string, nint> find)
    {
        _atlas = atlas;
        void* F(string n) => find(n) is not 0 and var f ? (void*)f : throw new NotSupportedException("OpenGL has no " + n);
        _enable = (delegate* unmanaged<uint, void>)F("glEnable"); _disable = (delegate* unmanaged<uint, void>)F("glDisable"); _clear = (delegate* unmanaged<uint, void>)F("glClear");
        _useProgram = (delegate* unmanaged<uint, void>)F("glUseProgram"); _compile = (delegate* unmanaged<uint, void>)F("glCompileShader"); _link = (delegate* unmanaged<uint, void>)F("glLinkProgram");
        _enableArray = (delegate* unmanaged<uint, void>)F("glEnableVertexAttribArray"); _deleteProgram = (delegate* unmanaged<uint, void>)F("glDeleteProgram");
        _createShader = (delegate* unmanaged<uint, uint>)F("glCreateShader"); _createProgram = (delegate* unmanaged<uint>)F("glCreateProgram"); _getError = (delegate* unmanaged<uint>)F("glGetError");
        _attach = (delegate* unmanaged<uint, uint, void>)F("glAttachShader"); _blend = (delegate* unmanaged<uint, uint, void>)F("glBlendFunc");
        _bindTexture = (delegate* unmanaged<uint, uint, void>)F("glBindTexture"); _bindBuffer = (delegate* unmanaged<uint, uint, void>)F("glBindBuffer");
        _viewport = (delegate* unmanaged<int, int, int, int, void>)F("glViewport"); _scissor = (delegate* unmanaged<int, int, int, int, void>)F("glScissor");
        _clearColor = (delegate* unmanaged<float, float, float, float, void>)F("glClearColor");
        _source = (delegate* unmanaged<uint, int, byte**, int*, void>)F("glShaderSource");
        _shaderGet = (delegate* unmanaged<uint, uint, int*, void>)F("glGetShaderiv"); _programGet = (delegate* unmanaged<uint, uint, int*, void>)F("glGetProgramiv");
        _log = (delegate* unmanaged<uint, int, int*, byte*, void>)F("glGetShaderInfoLog");
        _bindAttribute = (delegate* unmanaged<uint, uint, byte*, void>)F("glBindAttribLocation"); _uniform = (delegate* unmanaged<uint, byte*, int>)F("glGetUniformLocation");
        _uniform4 = (delegate* unmanaged<int, float, float, float, float, void>)F("glUniform4f");
        _genTextures = (delegate* unmanaged<int, uint*, void>)F("glGenTextures"); _genBuffers = (delegate* unmanaged<int, uint*, void>)F("glGenBuffers");
        _deleteTextures = (delegate* unmanaged<int, uint*, void>)F("glDeleteTextures"); _deleteBuffers = (delegate* unmanaged<int, uint*, void>)F("glDeleteBuffers");
        _parameter = (delegate* unmanaged<uint, uint, int, void>)F("glTexParameteri");
        _image = (delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)F("glTexImage2D");
        _subImage = (delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)F("glTexSubImage2D");
        _pixelStore = (delegate* unmanaged<uint, int, void>)F("glPixelStorei");
        _bufferData = (delegate* unmanaged<uint, nint, void*, uint, void>)F("glBufferData");
        _attribute = (delegate* unmanaged<uint, int, uint, byte, int, void*, void>)F("glVertexAttribPointer");
        _drawElements = (delegate* unmanaged<uint, int, uint, void*, void>)F("glDrawElements");
        _string = (delegate* unmanaged<uint, byte*>)F("glGetString");
        _read = (delegate* unmanaged<int, int, int, int, uint, uint, void*, void>)F("glReadPixels");

        Card = Marshal.PtrToStringUTF8((nint)_string(0x1F01)) ?? "?";
        _program = _createProgram();
        _attach(_program, Shader(0x8B31, Vertex_)); _attach(_program, Shader(0x8B30, Pixel));
        string[] names = ["p", "t", "c"];
        for (uint i = 0; i < 3; i++) fixed (byte* n = Zero(names[i])) _bindAttribute(_program, i, n);
        _link(_program);
        int ok; _programGet(_program, 0x8B82, &ok);
        if (ok == 0) throw new InvalidOperationException("OpenGL can't link the shader.");
        fixed (byte* n = "k\0"u8) _k = _uniform(_program, n);
        uint b; _genBuffers(1, &b); _vertices = b; _genBuffers(1, &b); _corners = b;
        _bindBuffer(Elements, _corners);
        fixed (ushort* c = Batch.Corners) _bufferData(Elements, Batch.Corners.Length * 2, c, 0x88E4);
    }

    static byte[] Zero(string s) => Encoding.ASCII.GetBytes(s + "\0");

    uint Shader(uint kind, string text)
    {
        uint s = _createShader(kind);
        fixed (byte* t = Zero(text)) { byte* at = t; _source(s, 1, &at, null); }
        _compile(s);
        int ok; _shaderGet(s, 0x8B81, &ok);
        if (ok != 0) return s;
        byte* why = stackalloc byte[1024]; _log(s, 1023, null, why);
        throw new InvalidOperationException("OpenGL shader: " + Marshal.PtrToStringUTF8((nint)why));
    }

    void SendAtlas()
    {
        var pixels = _atlas.Pixels;
        _pixelStore(0xCF2, Atlas.Width); // rows are as long as the atlas
        if (_generation != _atlas.Generation)
        {
            uint t = _picture;
            if (t != 0) _deleteTextures(1, &t);
            _genTextures(1, &t); _picture = t;
            _bindTexture(Texture2D, t);
            _parameter(Texture2D, 0x2801, 0x2601); _parameter(Texture2D, 0x2800, 0x2601); // smooth
            _parameter(Texture2D, 0x2802, 0x812F); _parameter(Texture2D, 0x2803, 0x812F);
            _image(Texture2D, 0, 0x8058, Atlas.Width, _atlas.Height, 0, Bgra, Bytes, (void*)pixels.GetPixels());
            (_generation, _placed) = (_atlas.Generation, _atlas.Placed.Count);
        }
        _bindTexture(Texture2D, _picture);
        for (; _placed < _atlas.Placed.Count; _placed++)
        {
            var b = _atlas.Placed[_placed];
            _subImage(Texture2D, 0, b.X, b.Y, b.W, b.H, Bgra, Bytes, (byte*)pixels.GetPixels() + b.Y * pixels.RowBytes + b.X * 4);
        }
        _pixelStore(0xCF2, 0);
    }

    public void Draw(Batch batch, int width, int height)
    {
        SendAtlas();
        _viewport(0, 0, width, height);
        _disable(Scissor);
        _clearColor(0, 0, 0, 0); _clear(0x4000);
        if (batch.Quads == 0) return;
        _useProgram(_program);
        _uniform4(_k, 2f / width, 2f / height, 1f / Atlas.Width, 1f / _atlas.Height);
        _bindBuffer(Arrays, _vertices);
        fixed (Vertex* v = batch.Vertices) _bufferData(Arrays, batch.Quads * 4 * Vertex.Bytes, v, 0x88E0);
        _bindBuffer(Elements, _corners);
        _attribute(0, 2, Float, 0, Vertex.Bytes, (void*)0); _attribute(1, 2, Float, 0, Vertex.Bytes, (void*)8); _attribute(2, 4, Bytes, 1, Vertex.Bytes, (void*)16);
        for (uint i = 0; i < 3; i++) _enableArray(i);
        _enable(Scissor);
        _blend(1, 0x303); // the colors are already multiplied by their opacity
        var all = new Box(0, 0, width, height);
        foreach (var part in batch.Parts)
        {
            var clip = part.Clip is { } b ? b.Cut(all) : all;
            if (clip.Empty) continue;
            if (part.Erase) _disable(Blend); else _enable(Blend);
            _scissor(clip.X, height - clip.Bottom, clip.W, clip.H); // OpenGL counts from the bottom
            _drawElements(4, part.Quads * 6, 0x1403, (void*)(part.FirstQuad * 12));
        }
        if (_getError() is not 0 and var e) throw new InvalidOperationException($"OpenGL error 0x{e:X}");
    }

    /// <summary>What was just drawn.</summary>
    public SKBitmap Read(int width, int height)
    {
        using var up = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        _read(0, 0, width, height, Bgra, Bytes, (void*)up.GetPixels());
        var b = new SKBitmap(up.Info);
        for (int y = 0; y < height; y++)
            new Span<byte>((byte*)up.GetPixels() + (height - 1 - y) * up.RowBytes, width * 4).CopyTo(new((byte*)b.GetPixels() + y * b.RowBytes, width * 4));
        return b;
    }

    public void Dispose()
    {
        uint t = _picture, v = _vertices, c = _corners;
        if (t != 0) _deleteTextures(1, &t);
        _deleteBuffers(1, &v); _deleteBuffers(1, &c); _deleteProgram(_program);
    }
}
