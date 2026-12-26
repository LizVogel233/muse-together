using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace MuseTogether;

record FriendProfile([property:JsonPropertyName("name")] string? Name,[property:JsonPropertyName("avatar")] string? Avatar)
{
    public static FriendProfile Parse(byte[] bytes)
    {
        var json=System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        var data=JsonSerializer.Deserialize<FriendProfile>(json,new JsonSerializerOptions{MaxDepth=3,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow});
        if(data?.Avatar is {} preset && preset is not ("png" or "gif"))
        {
            var key=CatFace.Colors.Keys.FirstOrDefault(k=>Texts.Matches(k,preset.Trim()));
            if(key==null)throw new InvalidDataException();
            data=data with {Avatar=key};
        }
        if(data==null || data.Name==null && data.Avatar==null ||
           data.Name is {} name && (string.IsNullOrWhiteSpace(name)||name.Length>20||
            name.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)))throw new InvalidDataException();
        return data with {Name=data.Name?.Trim()};
    }
}
sealed partial class DesktopFeed
{
    public bool AcceptProfile {get;set;}
    string ProfilePath=>Path.ChangeExtension(chatPath,"json");
    string AnimationPath=>Path.ChangeExtension(chatPath,"gif");
    internal byte[]? IncomingGif {get;private set;}
    string PicturePath=>Path.ChangeExtension(chatPath,"png");
    public string ProfileFile=>Path.GetFileName(ProfilePath);
    public string PictureFile=>Path.GetFileName(PicturePath);
    string ProfileTip=>AcceptProfile?$"{T("允许更新 Muse 自己的昵称和头像")} · {ProfileFile} · {T("自定义头像请先写入")} {PictureFile} / {Path.GetFileName(AnimationPath)}\n":"";
    static byte[]? ReadSmall(string path,int limit)
    {
        var info=new FileInfo(path);
        if(!info.Exists)return null;
        if((info.Attributes&FileAttributes.ReparsePoint)!=0 || info.Length>limit)throw new InvalidDataException();
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(f.Length>limit)throw new InvalidDataException();
        var bytes=new byte[f.Length];f.ReadExactly(bytes);return bytes;
    }
    public FriendProfile? ReadProfile(out BitmapSource? image)
    {
        image=null;
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!AcceptProfile)return null;
        CheckDirectory();
        var bytes=ReadSmall(ProfilePath,2048);
        if(bytes==null)return null;
        var data=FriendProfile.Parse(bytes);
        IncomingGif=null;
        if(data.Avatar=="gif")
        {
            IncomingGif=ReadSmall(AnimationPath,8*1024*1024);
            if(IncomingGif==null)return null;
        }
        if(data.Avatar=="png")
        {
            var png=ReadSmall(PicturePath,2097152);
            if(png==null)return null;
            using var stream=new MemoryStream(png);
            var decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var bitmap=decoder.Frames[0];
            if(bitmap.PixelWidth>1024 || bitmap.PixelHeight>1024)throw new InvalidDataException();
            image=new WriteableBitmap(bitmap);image.Freeze();
        }
        return data;
    }
    public void ClearProfile()
    {
        CheckDirectory();File.Delete(ProfilePath);File.Delete(PicturePath);File.Delete(AnimationPath);IncomingGif=null;
    }
}

public partial class MainWindow
{
    string friendName="Muse",styleKey="蓝莓";
    string ProfileCache=>Path.Combine(AvatarDir,"friend.json");
    void ShowName()
    {
        FriendName.Text=friendName+"  ✎";FriendName.ToolTip=friendName;
        DraftHint.Text=string.Format(L("写给 {0}…   Enter 发送"),friendName);
        foreach(StackPanel panel in Messages.Children)
            if(panel.Tag is TextBlock author)author.Text=friendName+(string)author.Tag;
    }
    internal void ApplyProfile(FriendProfile change,BitmapSource? image)
    {
        var next=new FriendProfile(change.Name??friendName,change.Avatar??styleKey);
        Directory.CreateDirectory(AvatarDir);
        if(image!=null)SavePhoto(false,image);
        File.WriteAllBytes(ProfileCache+".tmp",JsonSerializer.SerializeToUtf8Bytes(next));
        File.Move(ProfileCache+".tmp",ProfileCache,true);
        friendName=next.Name!;styleKey=next.Avatar!;
        if(change.Avatar!=null)
        {
            if(styleKey is not ("png" or "gif"))
            {
                FriendCat.Paint(styleKey);
                File.Delete(GifPath(false));
                if(File.Exists(PhotoPath(false)))File.Delete(PhotoPath(false));
            }
            SetPhoto(false,image);
        }
        ShowName();
    }
    internal void LoadProfile()
    {
        try
        {
            if(File.Exists(ProfileCache))
            {
                var profile=FriendProfile.Parse(File.ReadAllBytes(ProfileCache));
                friendName=profile.Name??"Muse";styleKey=profile.Avatar??"蓝莓";
                if(styleKey is not ("png" or "gif"))FriendCat.Paint(styleKey);
                ShowName();
            }
        }
        catch{Status.Text=L("无法读取 Muse 本地资料，使用默认头像。");}
    }
    void ProfileToggle(object sender,RoutedEventArgs e)
    {
        if(desktop==null)return;
        desktop.AcceptProfile=EditProfile.IsChecked==true;
        try{desktop.ClearProfile();}
        catch(IOException){Status.Text=L("资料文件暂时被占用。");}
        catch(UnauthorizedAccessException){Status.Text=L("无法移除资料更新文件。");}
        RefreshFeed();
    }
    void PollProfile()
    {
        if(desktop?.AcceptProfile!=true)return;
        try
        {
            var change=desktop.ReadProfile(out var image);
            if(change==null)return;
            if(desktop.IncomingGif is {} bytes)SaveGif(false,bytes,change);
            else ApplyProfile(change,image);
            desktop.ClearProfile();
            Status.Text=L("已更新 Muse 在本机显示的资料。");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Status.Text=L("本地资料正在写入或被占用，稍后重试。");}
        catch(Exception){Status.Text=L("未更新资料，请检查昵称、配色或 PNG 格式。");}
    }
}
