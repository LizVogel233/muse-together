using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MuseTogether;
static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app=new Application();
        if(args.Contains("--test") && args.Contains("--seek-spotify"))
        {
            try{File.WriteAllText("seek-result.txt",Task.Run(PlayerTests.CheckSpotify).GetAwaiter().GetResult());return 0;}
            catch(Exception ex){File.WriteAllText("seek-result.txt",ex.Message);return 1;}
        }
        if(!args.Contains("--test"))return app.Run(new MainWindow());
        var fixture=Path.Combine("local","preview-"+Guid.NewGuid().ToString("N"));
        var window=new MainWindow(Path.Combine(fixture,"settings"),fixture);
        try
        {
            var body=(FrameworkElement)window.Content;
            window.Content=null;
            var root=new System.Windows.Controls.Border{Child=body,Background=window.Background};
            root.Resources.MergedDictionaries.Add(window.Resources);
            root.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty,"Page");
            root.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"Ink");
            System.Windows.Documents.TextElement.SetFontFamily(root,window.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(root,14);
            Directory.CreateDirectory("local");
            void Render(int width,int height,string file)
            {
                for(int pass=0;pass<3;pass++)
                {
                    root.Measure(new Size(width,height));
                    root.Arrange(new Rect(0,0,width,height));
                    root.UpdateLayout();
                }
                if(window.RoomPane.Visibility==Visibility.Visible && window.PostButton.TranslatePoint(
                    new Point(0,window.PostButton.ActualHeight),window.RoomPane).Y>window.RoomPane.ActualHeight+1)
                    throw new Exception($"Chat input outside layout at {width} × {height}");
                if(window.MuseBubble.Visibility==Visibility.Visible && window.ArtFrame.Visibility==Visibility.Visible)
                {
                    var left=window.MyBubble.TranslatePoint(new Point(window.MyBubble.ActualWidth,0),window.Stage);
                    var right=window.MuseBubble.TranslatePoint(new Point(0,0),window.Stage);
                    var disc=window.DiscBox.TranslatePoint(new Point(0,0),window.Stage);
                    if(left.X>disc.X+1 || right.X<disc.X+window.DiscBox.ActualWidth-1 ||
                       right.Y+window.MuseBubble.ActualHeight>window.Stage.ActualHeight+1 ||
                       window.MuseLast.FontSize<15 || window.MuseLast.ActualHeight<window.MuseLast.LineHeight-1 ||
                       width>=500 && window.MuseLast.ActualHeight<2*window.MuseLast.LineHeight-1)
                        throw new Exception($"Message layout at {width} × {height}, left={left}, right={right}, disc={disc}, width={window.DiscBox.ActualWidth}, height={window.Stage.ActualHeight}, msg={window.MuseLast.ActualHeight}, bubble={window.MuseBubble.ActualHeight}, line={window.MuseLast.LineHeight}");
                }
                var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                target.Render(root);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(target));
                using var output=File.Create(file);png.Save(output);
            }
            if(window.LanguagePicker.SelectedIndex!=Texts.AutoIndex ||
                Texts.Index!=Texts.SystemIndex(System.Globalization.CultureInfo.CurrentUICulture))
                throw new Exception("Initial language");
            Render(1064,767,"preview.png");
            for(int i=0;i<Texts.Codes.Length;i++)
            {
                window.LanguagePicker.SelectedIndex=i;
                window.VoiceOptions.IsExpanded=true;
                Render(1064,1090,$"local/ui-{Texts.Codes[i]}.png");
                foreach(var button in new System.Windows.Controls.Control[]{window.Link,window.Setup,
                    window.RoomSetup,window.PostButton,window.AutoJoin,window.Audio,window.ShareCover,window.ShareSpectrum,
                    window.LyricsButton,window.Dictate,window.ShareVoice,window.ChartButton,window.CopySummary,window.SpeechLanguage,
                    window.Folder,window.RememberSong,window.KeepHistory,window.Nudge,window.Apps,window.Greetings,window.LanguagePicker})
                    if(button.ToolTip is not string {Length:>6})throw new Exception($"Missing tip {button.Name} in {Texts.Code}");
                if(i==6)Render(395,560,"local/ru-compact.png");
                if((string)window.PostButton.Content!=Texts.Get("发送") || (string)window.Link.Content!=Texts.Get("开始桌面共享"))
                    throw new Exception("Language "+Texts.Code);
            }
            window.LanguagePicker.SelectedIndex=0;
            window.VoiceOptions.IsExpanded=false;
            window.Cover.Source=DemoCover();
            window.Cover.Visibility=Visibility.Visible;
            window.Rotation.Angle=22;
            Render(1064,767,"local/cover.png");
            window.Rotation.Angle=0;
            window.AutoJoin.IsChecked=window.Greetings.IsChecked=true;
            window.ResumeIfEnabled();
            window.SetupWasCopied();
            Render(1064,830,"local/onboarding.png");
            void SimulateReceipt()
            {
                string entry=File.ReadAllText(Path.Combine(fixture,"now.txt"));
                var match=System.Text.RegularExpressions.Regex.Match(entry,@"ack-[a-f0-9]{32}\.txt");
                if(!match.Success)throw new Exception("Missing receipt address");
                File.WriteAllText(Path.Combine(fixture,match.Value),"ok");
                window.PollChat(Environment.TickCount64);
                window.PollChat(Environment.TickCount64);
                if(window.ReceiptNotice.Visibility==Visibility.Visible || window.ChatState.Text!="正在陪听" ||
                   File.ReadAllText(Path.Combine(fixture,"now.txt")).Contains(match.Value))
                    throw new Exception("Receipt confirmation failed");
            }
            window.DrawPresence(Environment.TickCount64+MainWindow.ReceiptTimeout+1000);
            if(window.Nudge.Content?.ToString()!="启用回执")throw new Exception("Receipt upgrade path");
            SimulateReceipt();
            if(window.Messages.Children.Count!=0)throw new Exception("Receipt leaked to conversation");
            window.AddMessage(true,"你也喜欢这一段吗？","演示留言");
            window.AddMessage(false,"嗯，刚才那段慢慢安静下来，好像窗外的雨也跟着小了一点。","演示回信");
            Render(1064,767,"local/bubbles.png");
            window.ShowLyrics(true);
            window.VoiceLine.Text="窗外正在下雨，记得带上雨伞。";
            window.LyricTime.Text="01:12–01:20";
            window.Song.Text="雨天散步";
            window.Artist.Text="Muse Together  ·  演示";
            window.Source.Text="演示  ·  播放中";
            window.Clock.Text="01:20   /   03:40";window.Progress.Value=80d/220;
            window.Transport.IsEnabled=true;
            window.Play.Content="\uE769";
            window.Audio.IsChecked=window.Dictate.IsChecked=true;
            window.Level.Value=42;
            window.Observation.Text="音量较平稳 · −23 dBFS · 低 / 中 / 高 46/48/6%";
            window.Status.Text="本机听写 · 演示片段";
            window.SetSongLanguage("zh");
            if(window.SongLanguage.Text!="自动 · 中文")throw new Exception("Language indicator");
            Render(1064,860,"local/lyrics.png");
            window.RenderSeekPreview(new SeekRange(220,0,220),window.SeekBar.ActualWidth*.75);
            Render(1064,860,"local/seek.png");
            if(window.SeekTime.Text!="02:45" || window.Progress.Value!=80d/220 || window.SeekTip.ActualWidth<20 ||
               Math.Abs(window.SeekThumb.Margin.Left+6.5-window.SeekBar.ActualWidth*80/220)>1)
                throw new Exception("Hover preview changed playback or clipped timestamp");
            window.SeekTip.Visibility=window.SeekThumb.Visibility=Visibility.Hidden;
            Render(390,510,"local/lyrics-mini.png");
            window.SetSongLanguage(null);
            if(window.SongLanguage.Visibility!=Visibility.Collapsed)throw new Exception("Stale song language");
            if(window.PostButton.TranslatePoint(new Point(0,window.PostButton.ActualHeight),window.RoomPane).Y>window.RoomPane.ActualHeight+1)
                throw new Exception("Compact lyric view clips chat input");
            window.AddMessage(true,"小时候一到下雨天，我就会抱着收音机坐在窗边。","已回复");
            window.AddMessage(false,"我好像知道你为什么喜欢这首了。前面有一点点沙沙的声音，跟窗外的雨很像。","本地回信");
            window.AddMessage(true,"你说要是我们可以一起出去散步，会走到哪里？","已回复");
            window.AddMessage(false,"沿着河堤一直走到路灯亮起来吧。要是又下雨了，我们就去街角的面包店躲一会儿。","本地回信");
            window.AddMessage(true,"那还要再买两个刚烤好的可颂。","已回复");
            window.AddMessage(false,"好呀，热的那个留给你。等雨停了，我们再听一首。","本地回信");
            window.DrawPresence(Environment.TickCount64+MainWindow.ReceiptTimeout+1000);
            Render(1240,810,"local/reconnect.png");
            if(window.Nudge.Content?.ToString()!="恢复陪听" || window.ReceiptNotice.Visibility!=Visibility.Visible)
                throw new Exception("Missing receipt help");
            Render(390,510,"local/reconnect-mini.png");
            if(window.ThreadView.ActualHeight<30 || window.Nudge.Visibility!=Visibility.Visible)
                throw new Exception("Compact reconnect action");
            Render(1490,900,"local/reconnect-wide.png");
            Press(window.ReceiptLater);
            if(window.ReceiptNotice.Visibility!=Visibility.Collapsed)throw new Exception("Snooze");
            SimulateReceipt();
            for(int i=0;i<4;i++)
            {
                Press((System.Windows.Controls.Button)window.Swatches.Children[i]);
                Render(1600,930,$"local/skin-{i}.png");
                if(window.ThreadView.ActualHeight<700 || window.ChatCard.ActualWidth<355 ||
                    window.ChatCard.TranslatePoint(new Point(),window.RoomPane).X<window.PlayerCard.ActualWidth)
                    throw new Exception("Wide conversation");
            }
            Press((System.Windows.Controls.Button)window.Swatches.Children[1]);
            void DragChat(double dx,double dy)
            {
                window.ChatDivider.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(dx,dy)
                    {RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragDeltaEvent});
            }
            double before=window.ChatCard.ActualWidth;
            DragChat(-80,0);
            Render(1600,930,"local/wide-resized.png");
            if(window.ChatCard.ActualWidth<before+75)throw new Exception("Drag wide chat");
            DragChat(80,0);
            Render(1064,840,"local/stack.png");
            before=window.ChatCard.ActualHeight;
            DragChat(0,-35);
            Render(1064,840,"local/stack-resized.png");
            if(window.ChatCard.ActualHeight<before+30)throw new Exception("Drag stacked chat");
            DragChat(0,35);
            Press(window.ChatFocus);
            Render(1064,767,"local/focus.png");
            if(window.ChatCard.ActualHeight<440 || window.ArtFrame.Visibility==Visibility.Visible ||
               window.Transport.ActualHeight<20)throw new Exception("Conversation focus");
            window.ThreadView.ScrollToTop();
            Render(1064,767,"local/history.png");
            if(window.Latest.Visibility!=Visibility.Visible)throw new Exception("Show return-to-latest action");
            window.AddMessage(false,"还有一段我也很喜欢。雨声渐渐小下来的时候，整座城市都变安静了，好像给我们留了一小会儿的空白。","主动来信");
            Render(1064,767,"local/history.png");
            if(window.ThreadView.VerticalOffset>2)throw new Exception("Incoming message interrupted review");
            Press(window.Latest);
            Render(1064,767,"local/latest.png");
            if(window.ThreadView.ScrollableHeight-window.ThreadView.VerticalOffset>2)throw new Exception("Jump to latest");
            Press(window.ChatFocus);
            Press((System.Windows.Controls.Button)window.Swatches.Children[0]);
            Render(1920,1020,"local/chat-desktop.png");
            Press(window.SwitchPane);
            Render(1920,1020,"local/chat-screen.png");
            if(window.ThreadView.ActualHeight<795)throw new Exception("Not enough space for long messages");
            Press(window.SwitchPane);
            window.Audio.IsChecked=window.Dictate.IsChecked=false;
            window.Status.Text="演示播放";
            window.ShowLyrics(false);
            Render(1920,990,"local/wide.png");
            void Press(System.Windows.Controls.Button button)=>button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Press(window.SwitchPane);
            Render(1920,990,"local/hidden.png");
            if(window.SettingsPane.Visibility!=Visibility.Collapsed || window.Rail.Width.Value!=0 ||
               window.Gap.Width.Value!=0 || window.RoomPane.ActualWidth<1870)
                throw new Exception("Hide settings");
            Press(window.SwitchPane);
            Press(window.FullButton);
            Render(1920,1080,"local/full.png");
            Press(window.SwitchPane);
            if(window.SettingsPane.Visibility!=Visibility.Visible)throw new Exception("Show settings inside full screen");
            Press(window.SwitchPane);
            if(window.WindowStyle!=WindowStyle.None || window.SettingsPane.Visibility!=Visibility.Collapsed ||
                window.WindowState!=WindowState.Maximized)throw new Exception("Full screen");
            Press(window.FullButton);
            Render(1064,767,"local/restored.png");
            if(window.SettingsPane.Visibility!=Visibility.Visible || window.WindowStyle!=WindowStyle.SingleBorderWindow
                || window.WindowState!=WindowState.Normal)throw new Exception("Restore settings");
            Render(500,760,"local/slim.png");
            Render(390,535,"local/mini.png");
            Press(window.SwitchPane);
            if(window.SettingsPane.Visibility!=Visibility.Visible || window.RoomPane.Visibility!=Visibility.Collapsed)
                throw new Exception("Compact settings");
            Press(window.SwitchPane);
            window.VoiceOptions.IsExpanded=true;
            Render(960,745,"local/options.png");
            window.Disconnect();
            File.Delete(Path.Combine(fixture,".musetogether"));
            Directory.Delete(fixture);
            Tests();
            RoomTests.Run();
            var report=new List<string>{"PASS: analyzer, pulse and history, player labels, context, revocation, desktop update, writer isolation, audio-only feed, cleanup, UI render"};
            report.Add("PASS spectrum: FFT, pitch, silence, freshness, reset, shared image and revocation");
            report.Add("PASS seek bounds, hover time and thumb alignment, voice overlap, silence, caption filter and mode restore");
            report.Add("PASS silent receipt, address rotation, timeout, recovery, snooze, old task upgrade and reconnect");
            report.Add("PASS adaptive chat columns and rows, drag resizing, focus mode, scroll position, four palettes and warm theme restore");
            report.Add("PASS hide/restore sidebar, compact settings, full screen and return, 48 localized avatar names, translated snapshot and replies");
            report.Add("PASS 5 screen sizes with long replies, isolated two-way file chat, out-of-order replies, nickname, color, PNG, permissions, profile reload and cleanup");
            report.Add("PASS eight localized setup prompts, reminders, summary text, tooltips, Windows language selection, custom profile paths, lyric layout");
            report.Add("PASS single setup, opt-in auto resume, address rotation, greeting context, same-song recall and withdrawal");
            report.Add("PASS GIF playback and reload, eight interface languages, saved preferences, conversation history, one-minute changes");
            if(args.Contains("--voice-fixture"))
            {
                foreach(int mode in new[]{1,2,0})
                    report.Add(Task.Run(()=>VoiceTest(mode,args.Contains("--turbo") && mode>0)).GetAwaiter().GetResult());
            }
            if(args.Contains("--language-fixture"))
            {
                foreach(int mode in new[]{1,2,0})
                    report.Add(Task.Run(()=>LanguageTest(mode,args.Contains("--turbo") && mode>0)).GetAwaiter().GetResult());
            }
            if(args.Contains("--spotify-cover"))
            {
                report.Add(Task.Run(async ()=>{
                    var manager=await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                    var spotify=manager.GetSessions().FirstOrDefault(s=>Players.Friendly(s.SourceAppUserModelId)=="Spotify");
                    if(spotify==null)return "No active Spotify session";
                    var thumbnail=(await spotify.TryGetMediaPropertiesAsync()).Thumbnail;
                    if(thumbnail==null)return "Spotify supplied no thumbnail";
                    var jpg=await MediaImage.Cover(thumbnail);
                    if(jpg==null)return "Thumbnail unavailable";
                    var cover=MediaImage.Decode(jpg);
                    return $"PASS Spotify cover decoded {cover.PixelWidth}x{cover.PixelHeight} in memory";
                }).GetAwaiter().GetResult());
            }
            if(args.Contains("--probe"))
            {
                static string Probe(Func<string> check)
                {
                    try{return check();}catch(Exception ex){return ex.GetType().Name+" "+ex.Message;}
                }
                report.Add("Windows media API: "+Probe(()=>Task.Run(async ()=>
                    (await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync())!=null?"OK":"not available").GetAwaiter().GetResult()));
                report.Add("Output device (no recording): "+Probe(()=>{using var cap=new NAudio.Wave.WasapiLoopbackCapture();return cap.WaveFormat.ToString();}));
            }
            File.WriteAllLines("test-result.txt",report);
            return 0;
        }
        catch(Exception e){File.WriteAllText("test-result.txt",e.ToString());return 1;}
    }
    // A landscape thumbnail exercises center cropping without reading a real player's media.
    static ImageSource DemoCover()
    {
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open())
        {
            var sky=new LinearGradientBrush(Color.FromRgb(83,74,152),Color.FromRgb(255,186,134),90);
            dc.DrawRectangle(sky,null,new Rect(0,0,600,310));
            dc.DrawEllipse(Brushes.LemonChiffon,null,new Point(340,163),57,57);
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(121,93,142)),null,
                Geometry.Parse("M0 210 L185 135 294 228 433 148 600 228 V400 H0Z"));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(62,55,110)),null,
                Geometry.Parse("M0 230 L125 178 295 270 480 186 600 206 V400 H0Z"));
            var sea=new LinearGradientBrush(Color.FromRgb(253,180,157),Color.FromRgb(93,93,163),90);
            dc.DrawRectangle(sea,null,new Rect(0,270,600,130));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(46,40,88)),null,
                Geometry.Parse("M0 255 Q260 265 365 400 H0Z M600 280 Q410 298 340 400 H600Z"));
        }
        return new DrawingImage(drawing);
    }
    static async Task<string> LanguageTest(int mode,bool enhanced)
    {
        using var model=new OfflineVoice("auto",mode,enhanced);
        var buffer=new VoiceBuffer(mode);
        var sequence=new List<string>();
        foreach(string language in new[]{"zh","en","zh"})
        {
            buffer.Clear();
            using var wav=new NAudio.Wave.WaveFileReader(Path.Combine("local",language=="zh"?"voice-test.wav":"voice-language-en.wav"));
            if(wav.WaveFormat.SampleRate!=16000 || wav.WaveFormat.Channels!=1 || wav.WaveFormat.BitsPerSample!=16)
                throw new InvalidDataException("Expected mono 16 kHz PCM16");
            var bytes=new byte[wav.Length];wav.ReadExactly(bytes);
            var samples=new float[bytes.Length/2];
            for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
            buffer.Write(samples,16000,1,10000);
            var block=buffer.Take(10000,out _,out var side)??throw new Exception("missing sample");
            var heard=await model.Recognize(block,side,CancellationToken.None);
            if(heard?.Language!=language || !heard.Text.Contains(language=="zh"?"下雨":"river",StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Mode {mode}: expected {language}, obtained {heard}");
            sequence.Add(heard.Language);
        }
        return $"PASS auto language mode {mode} {model.Backend}: "+string.Join(" → ",sequence);
    }
    static async Task<string> VoiceTest(int mode,bool enhanced)
    {
        using var wav=new NAudio.Wave.WaveFileReader(Path.Combine("local","voice-test.wav"));
        if(wav.WaveFormat.SampleRate!=16000 || wav.WaveFormat.Channels!=1 || wav.WaveFormat.BitsPerSample!=16)
            throw new InvalidDataException("Expected mono 16 kHz PCM16 speech fixture");
        var bytes=new byte[wav.Length];wav.ReadExactly(bytes);
        // Replay as 48 kHz stereo, through the same buffer used for WASAPI.
        var frames=new float[bytes.Length*3];
        for(int n=0;n<bytes.Length/2;n++)Array.Fill(frames,BitConverter.ToInt16(bytes,n*2)/32768f,n*6,6);
        var buffer=new VoiceBuffer(mode);
        buffer.Write(frames,48000,2,5000);
        var data=buffer.Take(5000,out int version,out var side)??throw new Exception("Empty voice fixture");
        using var model=new OfflineVoice("zh",mode,enhanced);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var heard=await model.Recognize(data,side,CancellationToken.None);
        string? result=heard?.Text;
        if(result==null || !result.Contains("下雨"))throw new Exception("Voice fixture mismatch: "+result);
        buffer.Clear();
        if(buffer.Generation==version || buffer.Take(5001,out _)!=null)throw new Exception("voice reset");
        string report=$"PASS {mode} {(enhanced?"Turbo":"Small")} {model.Backend}, Mandarin {data.Length/16000d:0.0}s, recognition {watch.Elapsed.TotalSeconds:0.0}s · "+result;
        // Include a long rolling window and interfering noise panned away from center.
        var mixed=new float[48000*2*20];
        var random=new Random(17);
        for(int i=0;i<frames.Length;i+=2)
        {
            int j=mixed.Length-frames.Length+i;
            mixed[j]=frames[i]+(float)(random.NextDouble()-.5)*.13f;
            mixed[j+1]=frames[i+1];
        }
        buffer.Write(mixed,48000,2,8000);
        var noisy=buffer.Take(8000,out _,out var contrast)??throw new Exception("Empty mixed sample");
        watch.Restart();
        var test=await model.Recognize(noisy,contrast,CancellationToken.None);
        if(enhanced && test?.Text.Contains("下雨")!=true)throw new Exception("Noisy fixture mismatch: "+test?.Text);
        return report+$" · {noisy.Length/16000}s + noise {watch.Elapsed.TotalSeconds:0.0}s · "+(test?.Text??"(none)");
    }
    static SpectrumChart TestSpectrum()
    {
        var analyzer=new Spectrum();
        var samples=new float[9600];
        double phase=0;
        for(int block=0;block<125;block++)
        {
            for(int j=0;j<samples.Length;j+=2)
            {
                double t=block*.1+j/96000d;
                double hz=t<10?250+110*Math.Sin(t*2)+45*Math.Sin(t*6):340;
                phase+=2*Math.PI*hz/48000;
                double signal=Math.Sin(phase);
                if(t<10)signal=(.55+.45*Math.Cos(t*5))*(signal+.35*Math.Sin(phase*3)+.2*Math.Sin(phase*6));
                samples[j]=samples[j+1]=(float)(signal*.21);
            }
            analyzer.Feed(samples,48000,2,block*100);
        }
        var data=analyzer.Snapshot(12500)??throw new Exception("no spectrum");
        var end=data.Columns[^1];
        if(data.Columns.Length!=Spectrum.Width || Math.Abs(end.Brightness-340)>3 ||
            end.Pitch is not (>338 and <342) || end.Bands.Max()<180 || !data.Summary.Contains("340"))
            throw new Exception($"spectrum calibration {end.Brightness} {end.Pitch} {data.Summary}");
        var chart=SpectrumChart.Draw(data);
        File.WriteAllBytes("local/spectrum-demo.png",chart.Png);
        if(analyzer.Snapshot(13500)!=null)throw new Exception("expired spectrum");
        analyzer.Reset();
        if(analyzer.Snapshot(12500)!=null)throw new Exception("reset spectrum");
        analyzer.Feed(new float[44100],44100,1,13500);
        if(analyzer.Snapshot(13500)!=null)throw new Exception("silent spectrum");
        return chart;
    }
    static void Tests()
    {
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
        var silence=new VoiceBuffer();
        silence.Write(new float[44100*6],44100,1,1);
        Check(silence.Take(1,out _)==null,"ignore silence");
        Check(!OfflineVoice.Useful("谢谢观看",.9f)&&!OfflineVoice.Useful("测试文本",.22f),"ignore uncertain voice");
        foreach(var (source,label) in new[]{("cloudmusic.exe","网易云音乐"),("QQMusic.exe","QQ 音乐"),("SpotifyAB.SpotifyMusic","Spotify"),("AppleMusic","Apple Music"),("chrome.exe","Chrome"),("msedge.exe","Edge"),("kugou.exe","酷狗音乐")})
            Check(Players.Friendly(source)==label,label);
        foreach(var freq in new[]{60,950,10500})
        {
            var meter=new Analyzer();
            float[] buf=new float[4800];
            for(int t=0;t<65;t++)
            {
                for(int i=0;i<buf.Length;i++)buf[i]=(float)(Math.Sin(2*Math.PI*freq*i/48000)*(t<45?.04:.4));
                meter.Feed(buf,48000,1,t*100);
            }
            var s=meter.Snapshot(6500)!;
            Check(s.Change=="声音明显变强" && Math.Abs(s.LevelDb+11)<.3,"gain");
            Check((freq==60?s.BassPercent:freq==950?s.MidPercent:s.HighPercent)>60,"bands");
            Check(meter.Snapshot(8000)==null,"idle");
        }
        var pulse=new Analyzer();
        for(int i=0;i<400;i++)
            pulse.Feed(Enumerable.Repeat(i%25==0?.5f:.01f,960).ToArray(),48000,1,i*20);
        var rhythm=pulse.Snapshot(8000)!;
        Check(rhythm.PulseBpm==120 && rhythm.LastTenSecondsDb.Count(v=>v!=null)>=8,"pulse and trail");
        pulse.Reset();
        Check(pulse.Snapshot(8000)==null,"reset");
        var m=new Moment(DateTimeOffset.UtcNow,new("Chrome","测试","作者","播放中",120,300),rhythm);
        Check(m.Description().Contains("02:00") && !m.Description().Contains("备注"),"description");
        var root=Path.Combine(Environment.CurrentDirectory,"local","test-"+Guid.NewGuid().ToString("N"));
        var text=Path.Combine(root,"now.txt");
        var frame=Path.Combine(root,"frame.jpg");
        var art=Path.Combine(root,"cover.jpg");
        var spectrum=Path.Combine(root,"spectrum.png");
        var chart=TestSpectrum();
        using(var feed=new DesktopFeed(root))
        {
            feed.Publish(m with{Speech="测试对白",SpectralHint=chart.Summary},null,chart.Png);
            Check(File.ReadAllBytes(spectrum).SequenceEqual(chart.Png) && File.ReadAllText(text).Contains("spectrum.png"),"publish spectrum");
            Check(File.ReadAllText(text).Contains("测试对白"),"speech sharing");
            feed.Publish(m);
            Check(!File.Exists(spectrum)&&!File.ReadAllText(text).Contains("频谱"),"revoke spectrum");
            Check(!File.ReadAllText(text).Contains("测试对白"),"speech sharing revoked");
            Check(!File.Exists(frame)&&!File.ReadAllText(text).Contains("备注"),"text only");
            feed.Publish(m,[1,2,3]);
            Check(File.Exists(art)&&!File.Exists(frame)&&File.ReadAllText(text).Contains("cover.jpg"),"art");
            feed.Publish(m,null);
            Check(!File.Exists(art),"cover off");
            try {using var duplicate=new DesktopFeed(root);throw new Exception("second writer");}
            catch(IOException){}
            Check(File.Exists(text),"protected first writer");
            Check(!File.ReadAllText(text).Contains("frame.jpg"),"no video output");
            feed.Publish(m with{Media=null},null);
            Check(!File.Exists(frame)&&!File.ReadAllText(text).Contains("测试")&&!File.ReadAllText(text).Contains("备注"),"withdraw");
            feed.Publish(m with{SpectralHint=chart.Summary},null,chart.Png);
        }
        Check(!File.Exists(frame)&&!File.Exists(text)&&!File.Exists(spectrum),"cleanup");
        File.Delete(Path.Combine(root,".musetogether"));
        // Windows can briefly retain delete-pending files after a reader closes.
        for(int attempt=0;;attempt++)
        {
            try {Directory.Delete(root);break;}
            catch(IOException) when(attempt<8){Thread.Sleep(50);}
        }
    }
}
