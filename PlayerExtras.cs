using System.Windows;
using System.Windows.Interop;
using Windows.Storage.Streams;

namespace MuseTogether;

public partial class MainWindow
{
    byte[]? coverBytes;
    int coverVersion;
    long nextCover;
    void ShowArtwork()
    {
        Record.Visibility=Visibility.Visible;
        Cover.Visibility=Cover.Source!=null?Visibility.Visible:Visibility.Collapsed;
    }
    void ClearArt()
    {
        coverVersion++;coverBytes=null;Cover.Source=null;nextCover=0;ShowArtwork();
    }
    async Task ReadCover(IRandomAccessStreamReference thumbnail,int version)
    {
        nextCover=Environment.TickCount64+5000;
        try
        {
            var data=await MediaImage.Cover(thumbnail).WaitAsync(TimeSpan.FromSeconds(4));
            if(data==null || version!=coverVersion || done || track==null)return;
            nextCover=Environment.TickCount64+(coverBytes==null?3200:30000);
            if(coverBytes!=null && coverBytes.AsSpan().SequenceEqual(data))return;
            Cover.Source=MediaImage.Decode(data);coverBytes=data;ShowArtwork();
            if(ShareCover.IsChecked==true)RefreshFeed();
        }
        catch { /* Player thumbnails are optional. A missing image must not interrupt playback. */ }
    }
    void CoverToggle(object sender,RoutedEventArgs e)
    {
        Status.Text=ShareCover.IsChecked==true?L("桌面共享将附带当前播放器提供的封面。"):L("封面已切回本地预览。");
        RefreshFeed();
    }
}
