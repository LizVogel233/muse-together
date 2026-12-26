using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MuseTogether;
static class RoomTests
{
    internal static void Run()
    {
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
        Check(MainWindow.PresenceAt(false,true,0,100,200)==Presence.Off &&
            MainWindow.PresenceAt(true,true,100,null,420099)==Presence.Waiting &&
            MainWindow.PresenceAt(true,false,0,null,420000)==Presence.Unconfirmed &&
            MainWindow.PresenceAt(true,true,0,800,180800)==Presence.Recent &&
            MainWindow.PresenceAt(true,true,0,800,420799)==Presence.Recent &&
            MainWindow.PresenceAt(true,true,0,800,420800)==Presence.Missing,"seven-minute receipt states");
        Check(SeekRange.From(false,200,0,200)==null && SeekRange.From(true,null,0,0)==null,"seek disabled");
        var bounds=SeekRange.From(true,200,5,198)!;
        Check(bounds.At(-1,440)==5 && bounds.At(220,440)==100 && bounds.At(640,440)==198,"scrub bounds");
        var heard=new Heard("窗外正在下雨，记得带伞。",.89);
        Check(heard.NewWords(heard)==null && new Heard("记得带伞。晚安",.76).NewWords(heard)?.Text=="晚安","overlap");
        Check(!OfflineVoice.Useful("请不吝点赞 订阅 转发",.92f),"spurious captions");
        var rolling=new VoiceBuffer(1);
        rolling.Write(Enumerable.Repeat(.05f,16000*5).ToArray(),16000,1,1000);
        Check(rolling.Take(1000,out _)!=null,"first sample");
        rolling.Write(new float[16000*5],16000,1,1100);
        Check(rolling.Take(1100,out _)==null,"do not decode an old phrase during silence");
        string root=Path.Combine("local","test-"+Guid.NewGuid().ToString("N"));
        string cache=Path.Combine(root,"settings"),live=Path.Combine(root,"live"),text=Path.Combine(live,"now.txt");
        string fakeProfile=Path.Combine(root,"Test User 音楽","MuseTogether","Live");
        var prompts=new HashSet<string>();
        var reminders=new HashSet<string>();
        var copies=new HashSet<string>();
        string[] locales=["zh-TW","en-GB","ja-JP","ko-KR","es-MX","fr-CA","ru-RU","de-AT"];
        string[] cadence=["每 2 分钟","every 2 minutes","2分ごとに","2분마다","cada 2 minutos","toutes les 2 minutes","каждые 2 минуты","alle 2 Minuten"];
        for(int i=0;i<locales.Length;i++)
        {
            Check(Texts.SystemIndex(new System.Globalization.CultureInfo(locales[i]))==i,"locale "+locales[i]);
            Texts.Select(i);
            Check(Texts.LanguageName(i)==Texts.Names[i] && !Texts.LanguageName(0).StartsWith("语言-"),"language choice "+Texts.Code);
            var task=Companion.Setup(fakeProfile);
            string entry=Path.Combine(fakeProfile,"now.txt");
            Check(task.Split(entry).Length==3 && task.Contains(cadence[i]) && task.Contains("15") &&
                task.Contains("Muse Together · ") && task.Contains("reply-") && task.Contains("hello-") &&
                task.Contains("spectrum.png") && task.Contains("cover.jpg") && task.Contains("UTF-8") &&
                task.Contains("ack-") && task.Contains("ok") &&
                !task.Contains("frame.jpg") && !task.Contains("{{now}}") && prompts.Add(task),"setup "+Texts.Code);
            Check(task.Contains("Goal") && task.Contains("Schedule") && task.Contains("now.txt") &&
                !task.Contains(@"C:\Users\") && task.Contains("chat-") && task.Contains("1024") &&
                task.Contains("GIF") && task.Contains("PNG"),"ongoing setup "+Texts.Code);
            foreach(var key in new[]{"只需发一次，接入聊天并设置每 2 分钟检查一次。",
                "首次接入会开启声音分析、频谱和主动来信，复制一段每 2 分钟检查一次的任务说明。发送后才会生效。"})
                Check(Texts.Get(key).Contains(cadence[i]),"setup cadence "+Texts.Code);
            var generated=task.Replace(entry,"");
            if(i!=0)Check(!generated.Contains("一起听")&&!generated.Contains("蓝莓")&&!generated.Contains("蜜糖"),"legacy prompt "+Texts.Code);
            if(i!=0 && i!=2)Check(!generated.Any(c=>c is >= '\u3400' and <= '\u9fff'),"unexpected Chinese "+Texts.Code);
            foreach(string key in CatFace.Colors.Keys)
            {
                string translated=Texts.Get(key);
                Check(task.Contains(translated),"preset in instructions "+translated);
                var bytes=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new{avatar=translated});
                Check(FriendProfile.Parse(bytes).Avatar==key,"localized avatar "+translated);
            }
            var reminder=Companion.Nudge(fakeProfile);
            Check(reminder.Contains(entry) && reminders.Add(reminder),"reminder "+Texts.Code);
            Check(copies.Add(new Moment(DateTimeOffset.Now,null,null).Description()),"summary "+Texts.Code);
        }
        Check(Texts.SystemIndex(new System.Globalization.CultureInfo("pt-BR"))==1 &&
            Texts.Choice("auto")==Texts.AutoIndex && Texts.Choice("ja")==2,"language fallback");
        var room=new MainWindow(cache);
        var now=DateTimeOffset.Now;
        var song=new Track("app","夜色","歌手","播放中",36,234);
        var moment=new Moment(now,song,null);
        var earlier=now.AddMinutes(-6);
        SavedLine[] history=[new(true,"以前没关联的留言",earlier),
            SavedLine.Create(true,"第一条",earlier,song),
            SavedLine.Create(true,"窗外\n下雨了",earlier,song),
            SavedLine.Create(false,"对方回信",earlier,song),
            SavedLine.Create(true,"这次的留言",now,song)];
        string? Recall(Track t)=>SavedLine.Recall(history,t,now);
        Check(Recall(song)=="窗外 下雨了" && Recall(song with {Artist="别人"})==null &&
            Recall(song with {Title="其他"})==null && Recall(song with {State="暂停"})==null &&
            Recall(song with {Artist=""})==null && SavedLine.Create(true,"关闭",earlier,null).Song==null,"memory boundaries");
        using(var feed=new DesktopFeed(live))
        {
            Texts.Select(1);
            feed.AcceptProfile=true;
            feed.Greetings(true);
            var preview=moment with{Media=song with {Title="Demo",Artist="Artist"},Memory="A note"};
            feed.Publish(preview,null,[1,2,3]);
            Check(!File.ReadAllText(text).Any(c=>c is >= '\u3400' and <= '\u9fff'),"English snapshot");
            var pendingId=feed.Post("Hello",now);
            string pendingFile=Path.Combine(live,feed.ChatName);
            var address=feed.ReceiptName;
            var receipt=Path.Combine(live,address);
            Check(File.ReadAllText(text).Contains(address),"current receipt");
            File.WriteAllText(receipt,"ok");
            File.SetLastWriteTimeUtc(receipt,DateTime.UtcNow.AddMinutes(-7));
            Check(feed.TakeReceipt(out var stale) && !stale.HasValue && address!=feed.ReceiptName,"stale receipt");
            var delayed=Path.Combine(live,feed.ReceiptName);
            File.WriteAllText(delayed,"ok");
            File.SetLastWriteTimeUtc(delayed,DateTime.UtcNow.AddMinutes(-5));
            Check(!feed.TakeReceipt(out _) && feed.TakeReceipt(out var late) && late.HasValue &&
                DateTimeOffset.UtcNow-late.Value>TimeSpan.FromMinutes(4),"accept delayed receipts without resetting their clock");
            File.WriteAllText(receipt,"ok");
            Check(!feed.TakeReceipt(out _) && File.Exists(receipt),"no previous address");
            File.Delete(receipt);
            receipt=Path.Combine(live,feed.ReceiptName);
            File.WriteAllText(receipt,"unrelated");
            Check(!feed.TakeReceipt(out _) && feed.TakeReceipt(out var invalid) && !invalid.HasValue,"invalid receipt");
            receipt=Path.Combine(live,feed.ReceiptName);
            File.WriteAllText(receipt,"o");
            Check(!feed.TakeReceipt(out _),"partial receipt");
            File.WriteAllText(receipt,"ok\n");
            Check(!feed.TakeReceipt(out _) && feed.TakeReceipt(out var stamp) && stamp.HasValue &&
                !File.Exists(receipt) && File.Exists(pendingFile),"receipt keeps pending");
            Check(File.ReadAllText(pendingFile).Contains("Reply file"),"English messages");
            Texts.Select(0);feed.RefreshChatLanguage();
            Check(File.ReadAllText(pendingFile).Contains("回信文件")&&File.ReadAllText(pendingFile).Contains(pendingId),"relabel in place");
            File.WriteAllText(Path.Combine(live,"reply-"+pendingId+".txt"),"OK");
            Check(feed.ReadReply()==null && feed.ReadReply()==(pendingId,"OK"),"language change preserves replies");
            feed.Greetings(false);
            feed.AcceptProfile=false;
            File.WriteAllText(Path.Combine(live,feed.ReceiptName),"ok");
        }
        using(var feed=new DesktopFeed(live))
        {
            Check(feed.GreetingFile==null&&feed.ReadGreeting()==null,"opt in");
            feed.Greetings(true);feed.Publish(moment,null);
            var dest=feed.GreetingFile!;
            Texts.Select(0);
            var setup=Companion.Setup(live);
            Check(setup.Contains(Path.Combine(live,"now.txt")) && setup.Contains("每 2 分钟") &&
                setup.Contains("原地更新") && !setup.Contains(dest) && !setup.Contains(feed.RoomId),"stable task");
            Check(File.ReadAllText(text).Contains(dest) && File.ReadAllText(text).Contains("这次打开后"),"address visible");
            var withMemory=moment with {Memory=Recall(song)};
            feed.Publish(withMemory,null);
            Check(File.ReadAllText(text).Contains("窗外 下雨了")&&!withMemory.Description().Contains("窗外"),"memory shared only in feed");
            var hello=Path.Combine(live,dest);
            File.WriteAllText(hello,"没有留言也能主动来信");
            Check(feed.ReadGreeting()==null&&feed.ReadGreeting()=="没有留言也能主动来信"&&
                feed.GreetingFile!=dest&&!File.Exists(hello)&&feed.ReadGreeting()==null,"unsolicited message");
            feed.Publish(moment,null);
            Check(File.ReadAllText(text).Contains("刚聊过")&&!File.ReadAllText(text).Contains("窗外"),"recent reply and revoke memory");
            feed.Greetings(false);feed.Publish(moment,null);
            Check(!File.ReadAllText(text).Contains("hello-"),"revoked");
            var first=feed.Post("留言甲",now);
            var second=feed.Post("留言乙",now);
            feed.Publish(moment,null);
            var file=Path.Combine(live,feed.ChatName);
            string Reply(string id)=>Path.Combine(live,"reply-"+id+".txt");
            Check(File.ReadAllText(text).Contains(feed.ChatName)&&File.ReadAllText(file).Contains("留言甲"),"message list");
            File.WriteAllText(Reply(second),"半条");
            Check(feed.ReadReply()==null,"partial");
            File.WriteAllText(Reply(second),"第二条的回复");
            Check(feed.ReadReply()==null&&feed.ReadReply()==(second,"第二条的回复"),"second first");
            Check(!File.ReadAllText(file).Contains("留言乙")&&File.ReadAllText(file).Contains("留言甲"),"unanswered");
            File.WriteAllText(Reply(first),"第一条的回复");
            Check(feed.ReadReply()==null&&feed.ReadReply()==(first,"第一条的回复")&&!File.Exists(file),"first second");
            var profile=Path.Combine(live,feed.ProfileFile);
            var picture=Path.Combine(live,feed.PictureFile);
            File.WriteAllText(profile,"""{"name":"云朵","avatar":"薄荷"}""");
            Check(feed.ReadProfile(out _)==null&&!File.ReadAllText(text).Contains(feed.ProfileFile),"profile off");
            feed.AcceptProfile=true;feed.Publish(moment,null);
            Check(File.ReadAllText(text).Contains(feed.ProfileFile)&&!File.ReadAllText(text).Contains(feed.ChatName),"profile on");
            var p=feed.ReadProfile(out var bitmap)!;
            room.ApplyProfile(p,bitmap);
            Check(room.FriendName.Text.Contains("云朵")&&room.MyPhoto.Source==null&&room.MusePhoto.Source==null,"local display");
            File.WriteAllText(profile,"""{"avatar":"../invalid.png"}""");
            try{feed.ReadProfile(out _);throw new Exception("accepted path");}catch(InvalidDataException){}
            File.WriteAllText(profile,"""{"avatar":"png"}""");
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,new byte[16],8)));
            using(var stream=File.Create(picture))png.Save(stream);
            p=feed.ReadProfile(out bitmap)!;room.ApplyProfile(p,bitmap);
            var reopen=new MainWindow(cache);
            reopen.LoadProfile();reopen.LoadPhotos();
            Check(reopen.FriendName.Text.Contains("云朵")&&reopen.MusePhoto.Source is BitmapSource {PixelWidth:2}&&reopen.MyPhoto.Source==null,"avatar reload");
            var gif=new GifBitmapEncoder();
            foreach(var color in new[]{0xFFFF0044u,0xFF00FF33u})
                gif.Frames.Add(BitmapFrame.Create(BitmapSource.Create(4,4,96,96,PixelFormats.Bgra32,null,Enumerable.Repeat(color,16).ToArray(),16)));
            using var animation=new MemoryStream();gif.Save(animation);
            var bytes=animation.ToArray();var sample=new AvatarGif(bytes);
            Check(sample.Frames.Count==2,"two frames");
            int[] a=new int[16],b=new int[16];
            sample.Frames[0].Image.CopyPixels(a,16,0);sample.Frames[1].Image.CopyPixels(b,16,0);
            Check(a[0]!=b[0],"distinct decoded GIF frames");
            reopen.SaveGif(true,bytes);reopen.SaveGif(false,bytes);
            var before=reopen.MyPhoto.Source;
            var frame=new System.Windows.Threading.DispatcherFrame();
            var stop=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
            var start=Environment.TickCount64;
            stop.Tick+=(_,_)=>{if(reopen.MyPhoto.Source!=before||Environment.TickCount64-start>2000)frame.Continue=false;};
            stop.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);stop.Stop();
            Check(reopen.MyPhoto.Source!=before,"GIF clock");
            reopen.StopAnimations();
            reopen.RestoreSession();
            reopen.LanguagePicker.SelectedIndex=6;
            reopen.VoiceMode.SelectedIndex=2;
            reopen.Greetings.IsChecked=true;reopen.ShareCover.IsChecked=true;reopen.SpeechLanguage.SelectedIndex=5;
            ((System.Windows.Controls.Button)reopen.Swatches.Children[1]).RaiseEvent(
                new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            reopen.AddMessage(true,"跨会话消息","已回复");reopen.AddMessage(false,"收到","本地回信");reopen.SaveSession();
            var next=new MainWindow(cache,live);
            next.LoadProfile();next.LoadPhotos();next.RestoreSession();
            Check(next.MyPhoto.Source!=null&&next.MusePhoto.Source!=null,"GIF reopen");
            Check(next.VoiceMode.SelectedIndex==2,"saved transcription mode");
            Check(next.LanguagePicker.SelectedIndex==6&&next.ShareCover.IsChecked==true&&next.Greetings.IsChecked==true&&next.SpeechLanguage.SelectedIndex==5,"prefs");
            Check(next.ThemeName.Text==Texts.Get("奶油暖白") && next.Background is SolidColorBrush bg &&
                bg.Color==Color.FromRgb(243,238,230),"warm theme restored");
            Check(next.Messages.Children.Count==2&&next.MyBubble.Visibility!=System.Windows.Visibility.Visible,"history");
            Check(next.AutoJoin.IsChecked==false && next.RememberSong.IsChecked==false,"no silent migration");
            next.AutoJoin.IsChecked=next.RememberSong.IsChecked=true;
            next.SetupWasCopied();
            next.StopAnimations();Texts.Select(0);
            var last=feed.Post("清理测试",now);File.WriteAllText(Reply(last),"待处理");
            feed.Greetings(true);File.WriteAllText(Path.Combine(live,feed.GreetingFile!),"清理未读主动消息");
        }
        var restart=new MainWindow(cache,live);
        restart.RestoreSession();restart.ResumeIfEnabled();
        Check(File.Exists(text)&&File.ReadAllText(text).Contains("hello-")&&restart.RememberSong.IsChecked==true &&
             (string)restart.Setup.Content==Texts.Get("再次复制接入说明"),"auto share on restart");
        var firstFeed=File.ReadAllText(text);
        string ack=System.Text.RegularExpressions.Regex.Match(firstFeed,@"ack-[0-9a-f]{32}\.txt").Value;
        File.WriteAllText(Path.Combine(live,ack),"ok");
        restart.PollChat(Environment.TickCount64);
        restart.PollChat(Environment.TickCount64);
        Check(restart.ChatState.Text==Texts.Get("正在陪听") && restart.Messages.Children.Count==2,"silent receipt");
        restart.Disconnect();
        Check(!File.Exists(text),"pause");
        restart.ResumeIfEnabled();
        Check(!File.ReadAllText(text).Contains(ack) && restart.ChatState.Text==Texts.Get("等待回执"),"presence reset");
        restart.DrawPresence(Environment.TickCount64+MainWindow.ReceiptTimeout+1000);
        Check(restart.Nudge.Content?.ToString()==Texts.Get("恢复陪听"),"reconnect after restart");
        Check(!firstFeed.Split('\n')[2].Equals(File.ReadAllLines(text)[2]),"new session on resume");
        restart.Disconnect();
        restart.AutoJoin.IsChecked=false;restart.SaveSession();
        var manual=new MainWindow(cache,live);
        manual.RestoreSession();manual.ResumeIfEnabled();
        Check(!File.Exists(text),"auto opt out persists");
        Texts.Select(0);
        Check(Directory.GetFiles(live).All(x=>Path.GetFileName(x)==".musetogether"),"session cleanup");
        File.Delete(Path.Combine(cache,"muse.png"));File.Delete(Path.Combine(cache,"friend.json"));
        File.Delete(Path.Combine(live,".musetogether"));
        foreach(var file in new[]{"muse.gif","player.gif","conversation.json","preferences.json"})File.Delete(Path.Combine(cache,file));
        Directory.Delete(cache);Directory.Delete(live);Directory.Delete(root);
    }
}
