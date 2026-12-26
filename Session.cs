using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace MuseTogether;

record SavedLine(bool Mine,string Text,DateTimeOffset At,string? Song=null,string? Artist=null)
{
    static bool Known(Track? track)=>track is {State:"播放中"} &&
        !string.IsNullOrWhiteSpace(track.Title) && !string.IsNullOrWhiteSpace(track.Artist);

    public static SavedLine Create(bool mine,string line,DateTimeOffset at,Track? track)=>
        mine && Known(track)?new(true,line,at,track!.Title.Trim(),track.Artist.Trim()):new(mine,line,at);

    public static string? Recall(IEnumerable<SavedLine> lines,Track? track,DateTimeOffset since)
    {
        if(!Known(track))return null;
        var match=lines.LastOrDefault(x=>x.Mine && x.At<since &&
            string.Equals(x.Song,track!.Title.Trim(),StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Artist,track.Artist.Trim(),StringComparison.OrdinalIgnoreCase));
        return match==null?null:Track.Clean(match.Text.ReplaceLineEndings(" "));
    }
}
record Preferences(string Language,string Player,int Speech,bool Analyze,bool Dictate,bool ShareSpeech,
    bool Cover,bool Spectrum,bool Greetings,bool EditProfile,bool KeepHistory,bool VoiceOpen,
    double Width,double Height,bool Maximized,bool Chart,bool AutoJoin=false,bool SetupCopied=false,bool RememberSong=false,bool SidebarHidden=false,
    int Theme=0,double WideChatShare=0,double StackChatShare=0,int Mode=1,bool HasReceipts=false);

public partial class MainWindow
{
    string PrefPath=>Path.Combine(AvatarDir,"preferences.json");
    string LogPath=>Path.Combine(AvatarDir,"conversation.json");
    readonly Queue<SavedLine> recentLines=new();
    bool remember,sessionReady;
    DateTimeOffset trackSince;
    static void StoreData<T>(string path,T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(value));File.Move(temp,path,true);}
        finally{File.Delete(temp);}
    }
    static T? LoadData<T>(string path,int limit)
    {
        var info=new FileInfo(path);
        if(!info.Exists || info.Length>limit)return default;
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path));
    }
    internal void SaveSession()
    {
        if(!sessionReady)return;
        try
        {
            var bounds=RestoreBounds;
            var p=new Preferences(LanguagePicker.SelectedIndex==Texts.AutoIndex?"auto":Texts.Code,choice.Name,SpeechLanguage.SelectedIndex,Audio.IsChecked==true,
                Dictate.IsChecked==true,ShareVoice.IsChecked==true,ShareCover.IsChecked==true,ShareSpectrum.IsChecked==true,
                Greetings.IsChecked==true,EditProfile.IsChecked==true,KeepHistory.IsChecked==true,VoiceOptions.IsExpanded,
                bounds.IsEmpty?Width:bounds.Width,bounds.IsEmpty?Height:bounds.Height,
                (fullscreen?previousState:WindowState)==WindowState.Maximized,ChartLayer.Visibility==Visibility.Visible,
                AutoJoin.IsChecked==true,setupCopied,RememberSong.IsChecked==true,sidebarHidden,themeIndex,wideChatShare,stackChatShare,VoiceMode.SelectedIndex,hasReceipts);
            StoreData(PrefPath,p);
        }
        catch{Status.Text=L("无法保存本机设置");}
    }
    internal void RestoreSession()
    {
        if(sessionReady)return;
        try
        {
            var p=LoadData<Preferences>(PrefPath,32768);
            if(p!=null)
            {
                sidebarHidden=p.SidebarHidden;
                wideChatShare=Math.Clamp(p.WideChatShare,0,.76);
                stackChatShare=Math.Clamp(p.StackChatShare,0,.85);
                ApplyTheme(p.Theme);
                LanguagePicker.SelectedIndex=Texts.Choice(p.Language);
                Width=Math.Clamp(p.Width,MinWidth,Math.Max(MinWidth,SystemParameters.WorkArea.Width));
                Height=Math.Clamp(p.Height,MinHeight,Math.Max(MinHeight,SystemParameters.WorkArea.Height));
                if(p.Maximized)WindowState=WindowState.Maximized;
                if(p.Player==Players.None.Name)Apps.SelectedItem=Players.None;
                else if(!string.IsNullOrWhiteSpace(p.Player)&&p.Player!=Players.Auto.Name)
                {
                    choice=new(null,p.Player);
                    players.Items.Add(choice);Apps.Items.Refresh();Apps.SelectedItem=choice;
                }
                SpeechLanguage.SelectedIndex=Math.Clamp(p.Speech,0,SpeechLanguage.Items.Count-1);
                VoiceMode.SelectedIndex=Math.Clamp(p.Mode,0,2);
                EditProfile.IsChecked=p.EditProfile;Greetings.IsChecked=p.Greetings;ShareCover.IsChecked=p.Cover;
                KeepHistory.IsChecked=p.KeepHistory;VoiceOptions.IsExpanded=p.VoiceOpen;
                AutoJoin.IsChecked=p.AutoJoin;setupCopied=p.SetupCopied;
                hasReceipts=p.HasReceipts;
                RememberSong.IsChecked=p.RememberSong && p.KeepHistory;
                if(p.Analyze){Audio.IsChecked=true;AudioClick(this,new());}
                if(audio!=null){ShareSpectrum.IsChecked=p.Spectrum;ShowChart(p.Chart);}
                if(p.Dictate)
                {
                    Dictate.IsChecked=true;
                    if(p.AutoJoin)StartDictation();else DictateClick(this,new());
                    if(speechWork!=null)ShareVoice.IsChecked=p.ShareSpeech;
                }
            }
        }
        catch{Status.Text=L("无法读取本机设置");}
        SetupLabels();
        UpdateRoomSize(Layout.ActualWidth,Layout.ActualHeight);
        sessionReady=true;
        remember=KeepHistory.IsChecked==true;
        if(!remember)return;
        try
        {
            foreach(var old in (LoadData<SavedLine[]>(LogPath,12000000)??[]).TakeLast(100))
            {
                if(string.IsNullOrWhiteSpace(old.Text)||old.Text.Length>16384)continue;
                recentLines.Enqueue(old);
                AddMessage(old.Mine,old.Text,L("历史消息"),old.At);
            }
        }
        catch{Status.Text=L("无法读取聊天记录");}
    }
    void SaveLine(SavedLine line)
    {
        recentLines.Enqueue(line);
        while(recentLines.Count>100)recentLines.Dequeue();
        try{StoreData(LogPath,recentLines);}
        catch{Status.Text=L("无法保存聊天记录");}
    }
    void MemoryClick(object sender,RoutedEventArgs e)
    {
        if(!remember)
        {
            RememberSong.IsChecked=false;
            Status.Text=L("请先开启本机聊天记录");
            return;
        }
        SaveSession();
        RefreshFeed();
    }
    void HistoryClick(object sender,RoutedEventArgs e)
    {
        remember=KeepHistory.IsChecked==true;
        if(!remember)
        {
            RememberSong.IsChecked=false;
            recentLines.Clear();
            try{File.Delete(LogPath);}
            catch{Status.Text=L("无法清空记录");}
        }
        SaveSession();
        RefreshFeed();
    }
    void ClearHistoryClick(object sender,RoutedEventArgs e)
    {
        if(MessageBox.Show(this,L("清空本机聊天记录？未回复的留言仍可收到回信。"),"Muse Together",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try
        {
            File.Delete(LogPath);recentLines.Clear();RefreshFeed();Messages.Children.Clear();
            MyBubble.Visibility=MuseBubble.Visibility=Visibility.Collapsed;
            MyLast.Text=MuseLast.Text="";MyBubble.ToolTip=MuseBubble.ToolTip=null;
            Intro.Visibility=Visibility.Visible;Status.Text=L("已清空本机聊天记录");
        }
        catch{Status.Text=L("无法清空记录");}
    }
}
