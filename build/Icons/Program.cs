using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

// Generate the same branch mark as the in-window vector at each native icon resolution.
string output = Directory.CreateDirectory(args.Single()).FullName;
static byte[] Render(int size, bool padded)
{
    using var bitmap = new SKBitmap(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent);
    if (padded) canvas.Translate(size*0.095f, size*0.095f);
    canvas.Scale(size * (padded?0.81f:1f)/35);
    using var paint = new SKPaint { IsAntialias=true, Color=SKColor.Parse("#245DDD") };
    canvas.DrawRoundRect(new SKRect(0,0,35,35),8.75f,8.75f,paint);
    paint.Color=SKColors.White;
    paint.IsStroke=true;
    paint.StrokeWidth=2.4f;
    paint.StrokeCap=SKStrokeCap.Round;
    using var path=new SKPath();
    path.MoveTo(10,10);
    path.LineTo(10,24);
    path.MoveTo(25,10);
    path.CubicTo(25,18,10,16,10,24);
    canvas.DrawPath(path,paint);
    paint.IsStroke=false;
    canvas.DrawCircle(10,10,3.6f,paint);
    canvas.DrawCircle(10,24,3.6f,paint);
    paint.Color=SKColor.Parse("#70F2CC");
    canvas.DrawCircle(25,10,4.3f,paint);
    using var image=SKImage.FromBitmap(bitmap);
    using var data=image.Encode(SKEncodedImageFormat.Png,100);
    return data.ToArray();
}
File.WriteAllBytes(Path.Combine(output,"app.png"),Render(256,false));
using (var ico=new BinaryWriter(File.Create(Path.Combine(output,"app.ico"))))
{
    int[] sizes=[16,24,32,48,64,128,256];
    var icons=sizes.Select(s=>Render(s,false)).ToArray();
    ico.Write((short)0);
    ico.Write((short)1);
    ico.Write((short)sizes.Length);
    int offset=6+16*sizes.Length;
    for(int i=0;i<sizes.Length;i++)
    {
        ico.Write((byte)sizes[i]);
        ico.Write((byte)sizes[i]);
        ico.Write((short)0);
        ico.Write((short)1);
        ico.Write((short)32);
        ico.Write(icons[i].Length);
        ico.Write(offset);
        offset+=icons[i].Length;
    }
    foreach (var png in icons) ico.Write(png);
}
using (var icns=new BinaryWriter(File.Create(Path.Combine(output,"app.icns"))))
{
    void Tag(string type,int length)
    {
        icns.Write(Encoding.ASCII.GetBytes(type));
        icns.Write(BinaryPrimitives.ReverseEndianness(length));
    }
    var icons = new Dictionary<string,int>
    {
        ["icp4"]=16, ["icp5"]=32, ["icp6"]=64, ["ic07"]=128, ["ic08"]=256, ["ic09"]=512,
        ["ic10"]=1024, ["ic11"]=32, ["ic12"]=64, ["ic13"]=256, ["ic14"]=512
    };
    var data=icons.ToDictionary(pair=>pair.Key,pair=>Render(pair.Value,true));
    Tag("icns",8+data.Values.Sum(v=>8+v.Length));
    foreach (var (tag,image) in data) { Tag(tag,8+image.Length); icns.Write(image); }
}
