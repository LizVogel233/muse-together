using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MuseTogether;

// Compose partial GIF frames in logical-screen coordinates, including disposal 2 and 3.
sealed class AvatarGif
{
    internal readonly List<(BitmapSource Image,int Delay)> Frames=new();
    readonly DispatcherTimer clock=new(DispatcherPriority.Background);
    int index;
    public AvatarGif(byte[] data)
    {
        if(data.Length>16*1024*1024 || data.Length<13 || !data.AsSpan(0,3).SequenceEqual("GIF"u8))throw new InvalidDataException();
        int width=BitConverter.ToUInt16(data,6),height=BitConverter.ToUInt16(data,8);
        if(width==0||height==0||width>2048||height>2048)throw new InvalidDataException();
        using var stream=new MemoryStream(data);
        var decoder=new GifBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand);
        if(decoder.Frames.Count is 0 or >600 || (long)width*height*decoder.Frames.Count>32000000)throw new InvalidDataException();
        int[] canvas=new int[width*height];
        foreach(var f in decoder.Frames)
        {
            var meta=f.Metadata as BitmapMetadata;
            int Get(string key)=>Convert.ToInt32(meta?.GetQuery(key)??0);
            int left=Get("/imgdesc/Left"),top=Get("/imgdesc/Top");
            int w=f.PixelWidth,h=f.PixelHeight;
            if(left+w>width||top+h>height)throw new InvalidDataException();
            int disposal=Get("/grctlext/Disposal"),delay=Get("/grctlext/Delay")*10;
            int[]? prior=disposal==3?(int[])canvas.Clone():null;
            var converted=new FormatConvertedBitmap(f,PixelFormats.Bgra32,null,0);
            int[] patch=new int[w*h];converted.CopyPixels(patch,w*4,0);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int pixel=patch[y*w+x];
                if((pixel>>24)!=0)canvas[(top+y)*width+left+x]=pixel;
            }
            var image=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,canvas,width*4);
            image.Freeze();
            Frames.Add((image,delay==0?100:Math.Max(20,delay)));
            if(disposal==2)for(int y=0;y<h;y++)Array.Clear(canvas,(top+y)*width+left,w);
            else if(prior!=null)canvas=prior;
        }
    }
    public void Play(Image target)
    {
        target.Source=Frames[0].Image;
        if(Frames.Count==1)return;
        clock.Interval=TimeSpan.FromMilliseconds(Frames[0].Delay);
        clock.Tick+=(_,_)=>{
            index=(index+1)%Frames.Count;
            target.Source=Frames[index].Image;
            clock.Interval=TimeSpan.FromMilliseconds(Frames[index].Delay);
        };
        clock.Start();
    }
    public void Stop()=>clock.Stop();
}

public partial class MainWindow
{
    readonly AvatarGif?[] animations=new AvatarGif?[2];
    internal void StopAnimations(){foreach(var a in animations)a?.Stop();}
    string GifPath(bool mine)=>Path.ChangeExtension(PhotoPath(mine),"gif");
    void DisplayGif(bool mine,AvatarGif gif)
    {
        SetPhoto(mine,gif.Frames[0].Image);
        animations[mine?0:1]=gif;
        gif.Play(mine?MyPhoto:MusePhoto);
    }
    internal void SaveGif(bool mine,byte[] bytes,FriendProfile? profile=null)
    {
        var gif=new AvatarGif(bytes);
        Directory.CreateDirectory(AvatarDir);
        string path=GifPath(mine);
        File.WriteAllBytes(path+".tmp",bytes);
        File.Move(path+".tmp",path,true);
        if(!mine)ApplyProfile(profile??new(null,"gif"),null);
        File.Delete(PhotoPath(mine));
        DisplayGif(mine,gif);
    }
}
