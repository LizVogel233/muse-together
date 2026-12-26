using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MuseTogether;

public partial class MainWindow
{
    CancellationTokenSource? speechWork;
    CancellationTokenSource? modelDownload;
    string? engine;
    string? recognizedCode;
    internal void SetSongLanguage(string? code)
    {
        recognizedCode=code;
        if(string.IsNullOrWhiteSpace(code) || code=="auto" || SpeechLanguage.SelectedIndex!=0)
        {
            SongLanguage.Text="";
            SongLanguage.Visibility=Visibility.Collapsed;
            return;
        }
        int index=Array.IndexOf(Texts.Codes,code);
        string name=index<0?code.ToUpperInvariant():Texts.Index==0?code switch
        {
            "zh"=>"中文","en"=>"英语","ja"=>"日语","ko"=>"韩语",
            "es"=>"西班牙语","fr"=>"法语","ru"=>"俄语","de"=>"德语",_=>Texts.Names[index]
        }:L("语言-"+code);
        SongLanguage.Text=Texts.Format("自动 · {0}",name);
        SongLanguage.Visibility=Visibility.Visible;
    }
    int downloadPercent;
    void ModeChanged(object sender,SelectionChangedEventArgs e)=>RefreshVoiceMode();
    void RefreshVoiceMode()
    {
        string[] labels=["轻盈","均衡","沉浸"];
        string[] hints=["短片段，适合低功耗设备。","核对相邻片段，减少断句和重复。","突出居中人声，必要时用混音复核。"];
        for(int i=0;i<labels.Length;i++)
            ((ComboBoxItem)VoiceMode.Items[i]).Content=L(labels[i]);
        int mode=Math.Max(0,VoiceMode.SelectedIndex);
        bool turbo=mode>0 && VoiceModels.Available;
        ModeHint.Text=(engine??(turbo?"Large v3 Turbo":"Small"))+"  ·  "+L(hints[mode]);
        VoiceMode.ToolTip=ModeHint.Text;
        GetModel.Visibility=modelDownload!=null || (mode!=0 && !turbo && speechWork==null)?Visibility.Visible:Visibility.Collapsed;
        GetModel.Content=modelDownload==null?L("下载增强模型 · 574 MB"):L("取消下载")+" · "+downloadPercent+"%";
        GetModel.ToolTip=L("从 Hugging Face 下载一次，听写在本机完成。");
        VoiceMode.IsEnabled=speechWork==null && modelDownload==null;
    }
    async void ModelClick(object sender,RoutedEventArgs e)
    {
        if(modelDownload!=null){modelDownload.Cancel();return;}
        using var work=new CancellationTokenSource();
        modelDownload=work;downloadPercent=0;RefreshVoiceMode();
        var progress=new Progress<int>(n=>{if(modelDownload==work){downloadPercent=n;RefreshVoiceMode();}});
        try
        {
            await Task.Run(()=>VoiceModels.Download(progress,work.Token));
            Status.Text=L("增强模型已就绪，下次开启听写时使用。");
        }
        catch(OperationCanceledException) when(work.IsCancellationRequested){}
        catch {Status.Text=L("下载未完成，点击重试。");}
        finally{modelDownload=null;RefreshVoiceMode();}
    }
    readonly Queue<(long At,string Line)> speechHistory=new();
    bool listenStartedAudio;
    long lastSample;
    static string VoicePrompt=>L("开启听写，看看小猫听到了什么。");

    void LyricsClick(object sender,RoutedEventArgs e)
    {
        Dictate.IsChecked=speechWork==null;
        DictateClick(sender,e);
    }
    internal void ShowLyrics(bool enabled)
    {
        LyricsBand.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
        LyricLabel.Text=L(enabled?"听写中":"歌词片段");
        Dictate.Content=L(enabled?"停止听写":"开启听写");
        LyricsButton.ToolTip=L(enabled?"停止听写，片段会从本机和共享摘要中清除。":"点击开启或停止本机听写。会分析电脑播放的声音，包括通话。仅在开启分享后才把文字提供给 Muse。");
        Dictate.ToolTip=LyricsButton.ToolTip;
        UpdateRoomSize(Layout.ActualWidth,Layout.ActualHeight);
    }
    void DictateClick(object sender,RoutedEventArgs e)
    {
        if(Dictate.IsChecked!=true){EndDictation();RefreshFeed();return;}
        if(MessageBox.Show(this,L("开始离线听写？默认输出包含通话和其他应用。不开麦，不保存原声。请在通话时关闭。"),
            L("本机听写"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
        {Dictate.IsChecked=false;return;}
        StartDictation();
    }
    void StartDictation()
    {
        listenStartedAudio=audio==null;
        if(audio==null){Audio.IsChecked=true;AudioClick(this,new());}
        if(audio==null){Dictate.IsChecked=false;return;}
        var language=(string)((ComboBoxItem)SpeechLanguage.SelectedItem).Tag;
        int mode=VoiceMode.SelectedIndex;
        var buffer=new VoiceBuffer(mode);
        var work=new CancellationTokenSource();
        speechWork=work;audio.Voice=buffer;
        RefreshVoiceMode();
        ShowLyrics(true);
        SpeechLanguage.IsEnabled=false;ShareVoice.IsEnabled=true;
        VoiceLine.Text=L("加载本机语音模型…");
        Status.Text=L("本机听写已开启，播放时每约 5 秒分析一次最近的声音。");
        _=ListenAsync(work,buffer,language,mode);
    }
    void VoiceShareClick(object sender,RoutedEventArgs e)
    {
        Status.Text=ShareVoice.IsChecked==true?L("摘要将包含最近 30 秒内的两段听写。"):L("听写已切回本机预览。");
        RefreshFeed();
    }
    void ResetSpeech()
    {
        SetSongLanguage(null);
        audio?.Voice?.Clear();
        speechHistory.Clear();lastSample=0;
        VoiceLine.ToolTip=null;LyricTime.Text="";
        VoiceLine.Text=speechWork!=null?L("等待新的人声片段…"):VoicePrompt;
    }
    void EndDictation()
    {
        var work=speechWork;
        speechWork=null;
        engine=null;RefreshVoiceMode();
        work?.Cancel();
        ShowLyrics(false);
        ResetSpeech();
        if(audio!=null)audio.Voice=null;
        Dictate.IsChecked=ShareVoice.IsChecked=false;
        ShareVoice.IsEnabled=false;SpeechLanguage.IsEnabled=true;
        if(listenStartedAudio && audio!=null && ShareSpectrum.IsChecked!=true)
        {
            audio.Dispose();audio=null;Audio.IsChecked=false;ResetSpectrum();
        }
        listenStartedAudio=false;
        if(work!=null)Status.Text=L("听写已停止，片段已清除。");
    }
    string? RecentSpeech()
    {
        var now=Environment.TickCount64;
        while(speechHistory.TryPeek(out var item)&&now-item.At>30000)speechHistory.Dequeue();
        if(lastSample!=0 && now-lastSample>12000 && speechWork!=null)
        {
            SetSongLanguage(null);
            VoiceLine.Text=L("等待新的声音…");
            VoiceLine.ToolTip=null;LyricTime.Text="";
        }
        if(ShareVoice.IsChecked!=true || speechHistory.Count==0)return null;
        return string.Join("\n",speechHistory.Select(x=>x.Line));
    }
    static readonly SemaphoreSlim inference=new(1);
    async Task ListenAsync(CancellationTokenSource work,VoiceBuffer buffer,string language,int mode)
    {
        var token=work.Token;
        OfflineVoice? model=null;
        bool acquired=false;
        Heard? previous=null;
        long priorAt=0;
        int priorGeneration=-1;
        try
        {
            await inference.WaitAsync(token);
            acquired=true;
            bool turbo=mode>0 && VoiceModels.Available;
            try{model=await Task.Run(()=>new OfflineVoice(language,mode,turbo),token);}
            catch(Exception ex) when(turbo && ex is not OperationCanceledException)
            {
                turbo=false;
                model=await Task.Run(()=>new OfflineVoice(language,0),token);
                Status.Text=L("增强模型不可用，正在使用轻盈模式。");
                mode=0;
            }
            token.ThrowIfCancellationRequested();
            engine=(turbo?"Large v3 Turbo":"Small")+" · "+model.Backend;
            RefreshVoiceMode();
            VoiceLine.Text=L("本机模型就绪，等待约 5 秒的声音…");
            while(!token.IsCancellationRequested)
            {
                await Task.Delay(300,token);
                long now=Environment.TickCount64;
                var block=buffer.Take(now,out int generation,out var side);
                if(block==null)continue;
                var end=track?.Seconds;
                var stamp=DateTime.Now;
                Heard? heard;
                try {heard=await Task.Run(()=>model.Recognize(block,mode==2?side:null,token),token);}
                finally {Array.Clear(block);if(side!=null)Array.Clear(side);}
                token.ThrowIfCancellationRequested();
                if(generation!=buffer.Generation || now<Environment.TickCount64-20000)continue;
                if(generation!=priorGeneration || now-priorAt>11000)previous=null;
                if(heard!=null && mode!=0 && heard.Score<.62)heard=null;
                var result=heard?.NewWords(previous);
                if(heard!=null){previous=heard;priorAt=now;priorGeneration=generation;}
                if(heard!=null && result==null)continue;
                lastSample=now;
                SetSongLanguage(language=="auto"?result?.Language:null);
                if(result==null)
                {
                    VoiceLine.Text=L("这一段没听清。");VoiceLine.ToolTip=null;LyricTime.Text="";
                    continue;
                }
                string range=end.HasValue?
                    $"{Track.Time(Math.Max(0,end.Value-block.Length/16000d))}–{Track.Time(Math.Max(0,end.Value-result.Lag))}":
                    $"{stamp:HH:mm:ss}";
                string line=$"≈ {range}  ·  "+(result.Score<.72?L("听得不太清")+" · ":"")+result.Text;
                VoiceLine.Text=result.Text;LyricTime.Text=(result.Score<.72?"≈ ":"")+range;VoiceLine.ToolTip=line;
                speechHistory.Enqueue((now,line));
                while(speechHistory.Count>2)speechHistory.Dequeue();
                if(ShareVoice.IsChecked==true)RefreshFeed();
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            if(speechWork==work)
            {
                EndDictation();RefreshFeed();
                Status.Text=ex is FileNotFoundException or InvalidDataException
                    ?L("操作失败，请重试。")+" "+OfflineVoice.Model
                    : L("操作失败，请重试。")+" runtimes / CPU · "+ex.GetType().Name;
            }
        }
        finally
        {
            work.Dispose();
            try{if(model!=null)await Task.Run(model.Dispose);}
            finally{if(acquired)inference.Release();}
        }
    }
}
