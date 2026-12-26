using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MuseTogether;

record SpectrumChart(BitmapSource Image,byte[] Png,string Summary)
{
    static readonly Color[] palette=new[]{"#15172D","#312963","#704DB0","#C26898","#F39073","#FFD27C","#FFF2CA"}
        .Select(s=>(Color)ColorConverter.ConvertFromString(s)).ToArray();
    static uint Pixel(int value)
    {
        double p=value*(palette.Length-1)/255d;
        int i=Math.Min((int)p,palette.Length-2);
        var a=palette[i];var b=palette[i+1];
        uint Mix(byte x,byte y)=>(uint)(x+(y-x)*(p-i));
        return Mix(a.R,b.R)<<16 | Mix(a.G,b.G)<<8 | Mix(a.B,b.B);
    }
    static readonly uint[] lut=Enumerable.Range(0,256).Select(Pixel).ToArray();
    public static SpectrumChart Draw(SpectrumWindow data)
    {
        const int w=Spectrum.Width,h=Spectrum.Rows, left=84,top=78,right=1044,bottom=366;
        const int scale=(right-left)/w;
        double Y(double frequency)=>bottom-(bottom-top)*Spectrum.HeightAt(frequency);
        int start=w-data.Columns.Length;
        var pixels=new uint[w*h];
        Array.Fill(pixels,0x101125u);
        for(int x=start;x<w;x++)
            for(int j=0;j<h;j++)pixels[(h-j-1)*w+x]=lut[data.Columns[x-start].Bands[j]];
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pixels,w*4);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            Brush Ink(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
            void Text(string text,double x,double y,int size=16,string color="#C3C4E2")=>
                dc.DrawText(new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"),size,Ink(color),1),new(x,y));
            dc.DrawRectangle(Ink("#1F2039"),null,new Rect(0,0,1080,480));
            Text(Texts.Get("系统混音")+"   /   12 s",32,21,24,"#FFF3EC");
            var mint=Ink("#83FFDF");
            dc.DrawEllipse(mint,null,new(513,39),4,4);
            Text(Texts.Get("周期音高估计"),527,27,17);
            Text(Texts.Get("弱"),759,27,17);
            dc.DrawRoundedRectangle(new LinearGradientBrush(new GradientStopCollection(palette.Select((c,i)=>
                new GradientStop(c,i/(palette.Length-1d)))),0),null,new Rect(790,34,210,10),5,5);
            Text(Texts.Get("强"),1014,27,17);
            dc.DrawImage(bitmap,new Rect(left,top,right-left,bottom-top));
            var grid=new Pen(Ink("#35E9DCFF"),1);
            foreach(var f in new[]{8000,4000,2000,1000,500,250,100,55})
            {
                double y=Y(f);
                dc.DrawLine(grid,new(left,y),new(right,y));
                Text(f>=1000?$"{f/1000}k Hz":$"{f} Hz",18,y-11,15);
            }
            Text(Texts.Get("音量"),25,394);
            dc.DrawRectangle(Ink("#15172D"),null,new Rect(left,384,right-left,44));
            for(int i=0;i<=4;i++)
            {
                int x=left+i*(right-left)/4;
                dc.DrawLine(grid,new(x,top),new(x,428));
                Text(i==4?Texts.Get("现在"):$"−{12-3*i} s",x-23,440);
            }
            var bar=Ink("#B3A3FC");
            for(int i=start;i<w;i++)
            {
                int x=left+i*scale;
                var col=data.Columns[i-start];
                if(col.Pitch is double f)dc.DrawEllipse(mint,null,new(x+2,Y(f)),1.8,1.8);
                double height=Math.Clamp(1+col.Level/60,0,1)*44;
                dc.DrawRectangle(bar,null,new Rect(x,428-height,3,height));
            }
        }
        var target=new RenderTargetBitmap(1080,480,96,96,PixelFormats.Pbgra32);
        target.Render(visual);target.Freeze();
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(target));
        using var stream=new MemoryStream();png.Save(stream);
        return new(target,stream.ToArray(),data.Summary);
    }
}
