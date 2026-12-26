using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace MuseTogether;

static class Texts
{
    public static readonly string[] Codes=["zh","en","ja","ko","es","fr","ru","de"];
    public static readonly string[] Names=["中文","English","日本語","한국어","Español","Français","Русский","Deutsch"];
    static readonly Dictionary<string,string[]> table=new();
    public static int AutoIndex=>Codes.Length;
    public static int SystemIndex(CultureInfo culture)
    {
        int i=Array.IndexOf(Codes,culture.TwoLetterISOLanguageName);
        return i>=0?i:Array.IndexOf(Codes,"en");
    }
    public static int Choice(string? code)
    {
        int i=Array.IndexOf(Codes,code);
        return i<0?AutoIndex:i;
    }
    public static int Index {get;private set;}=SystemIndex(CultureInfo.CurrentUICulture);
    public static string Code=>Codes[Index];
    public static string LanguageName(int i)=>Index==0?Names[i]:Get("语言-"+Codes[i]);
    static Texts()
    {
        using var reader=new StreamReader(typeof(Texts).Assembly.GetManifestResourceStream("MuseTogether.Languages.txt")!);
        while(reader.ReadLine() is {} line)
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            var cols=line.Split('|');
            if(cols.Length!=8||cols.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException(line);
            table.Add(cols[0],cols);
        }
    }
    public static string Get(string key)=>table.TryGetValue(key,out var values)?values[Index].Replace("&#x0a;","\n"):key;
    public static string Format(string key,params object[] values)=>string.Format(Get(key),values);
    public static bool Matches(string key,string value)=>table.TryGetValue(key,out var names) &&
        names.Contains(value,StringComparer.OrdinalIgnoreCase);
    public static void Select(int i)
    {
        Index=i>=0 && i<Codes.Length?i:SystemIndex(CultureInfo.CurrentUICulture);

    }
    public static ResourceDictionary Resources()
    {
        var strings=new ResourceDictionary();
        int n=0;
        foreach(var key in table.Keys)strings["loc"+n++]=Get(key);
        return strings;
    }
    public static string Relabel(string value)
    {
        foreach(var row in table.Values)if(row.Contains(value))return row[Index];
        return value;
    }
}
public partial class MainWindow
{
    readonly ComboBoxItem systemLanguage=new();
    static string L(string key)=>Texts.Get(key);
    void LanguageChanged(object sender,SelectionChangedEventArgs e)
    {
        if(LanguagePicker.SelectedIndex<0)return;
        Texts.Select(LanguagePicker.SelectedIndex);
        Layout.Resources=Texts.Resources();
        systemLanguage.Content=L("跟随系统");
        for(int i=0;i<Texts.Codes.Length;i++)
        {
            string name=Texts.LanguageName(i);
            ((ComboBoxItem)SpeechLanguage.Items[i+1]).Content=name;
            var item=(ComboBoxItem)LanguagePicker.Items[i];
            item.Content=name;
        }
        Title="Muse Together";
        SetupNotice.Visibility=Visibility.Collapsed;
        var sharing=desktop!=null;
        Badge.Text=L(sharing?"●   桌面共享中":"●   仅预览");
        DrawPresence(Environment.TickCount64);
        Status.Text=L(sharing?"共享开启":"本地模式  ·  尚未分享任何内容");
        RefreshThemeMenu();
        RefreshVoiceMode();
        SetSongLanguage(recognizedCode);
        RefreshChatActions();
        SetupLabels();
        ShowLyrics(speechWork!=null);
        if(speechWork==null)VoiceLine.Text=VoicePrompt;
        else if(VoiceLine.ToolTip==null)VoiceLine.Text=Texts.Relabel(VoiceLine.Text);
        if(track==null){Artist.Text=L("打开播放器，和 Muse 一起听。");Song.Text=L("放一首喜欢的歌吧");}
        foreach(StackPanel panel in Messages.Children)
        {
            if(panel.Children[0] is not StackPanel row)continue;
            if(row.Children[0] is TextBlock author&&panel.Tag==null)author.Text=L("我")+(string)author.Tag;
            if(row.Children[1] is TextBlock label)label.Text=Texts.Relabel(label.Text);
        }
        ShowName();SetPane();ShowChart(ChartLayer.Visibility==Visibility.Visible);
        changing=true;
        try{Apps.ItemsSource=null;Apps.ItemsSource=players.Items;Apps.SelectedItem=choice;}
        finally{changing=false;}
        if(sessionReady)
        {
            SaveSession();
            try{desktop?.RefreshChatLanguage();}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Status.Text=L("本地回信暂时无法读取，请检查文件权限。");}
            RefreshFeed();
        }
    }
}
