using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;
using BitmapEncoder=Windows.Graphics.Imaging.BitmapEncoder;
using BitmapDecoder=Windows.Graphics.Imaging.BitmapDecoder;

namespace MuseTogether;

// Artwork supplied by the Windows media session.
static class MediaImage
{
    public static BitmapImage Decode(byte[] bytes)
    {
        var image=new BitmapImage();
        using var stream=new MemoryStream(bytes);
        image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();
        image.Freeze();return image;
    }

    public static async Task<byte[]?> Cover(IRandomAccessStreamReference thumbnail)
    {
        using var input=await thumbnail.OpenReadAsync();
        if(input.Size==0 || input.Size>16*1024*1024)return null;
        var decoder=await BitmapDecoder.CreateAsync(input);
        if((long)decoder.PixelWidth*decoder.PixelHeight>36_000_000)return null;
        double scale=Math.Min(1,640.0/Math.Max(decoder.PixelWidth,decoder.PixelHeight));
        var transform=new BitmapTransform{ScaledWidth=(uint)Math.Max(1,decoder.PixelWidth*scale),
            ScaledHeight=(uint)Math.Max(1,decoder.PixelHeight*scale)};
        using var bmp=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
            transform,ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage);
        using var data=new InMemoryRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId,data);
        encoder.SetSoftwareBitmap(bmp);
        await encoder.FlushAsync();
        using var reader=new DataReader(data.GetInputStreamAt(0));
        await reader.LoadAsync((uint)data.Size);
        var result=new byte[data.Size];reader.ReadBytes(result);
        return result;
    }
}
