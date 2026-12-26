using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace MuseTogether;

static class VoiceModels
{
    public const string Digest="394221709CD5AD1F40C46E6031CA61BCE88931E6E088C188294C6D5A55FFA7E2";
    const long Size=574041195;
    const string FileName="ggml-large-v3-turbo-q5_0.bin";
    const string Url="https://huggingface.co/ggerganov/whisper.cpp/resolve/main/"+FileName;
    public static readonly string PathOnDisk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MuseTogether","Models",FileName);
    internal static volatile bool NeedsRepair;
    public static bool Available=>!NeedsRepair && new FileInfo(PathOnDisk) is {Exists:true,Length:Size};

    // Resume in small ranges. An incomplete or unverified file is never selected for inference.
    public static async Task Download(IProgress<int> progress,CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOnDisk)!);
        string temp=PathOnDisk+".download";
        using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(45)};
        bool valid;
        await using(var f=new FileStream(temp,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,81920,true))
        {
            if(f.Length>Size)f.SetLength(0);
            f.Position=f.Length;
            int percent=-1;
            byte[] bytes=new byte[81920];
            while(f.Position<Size)
            {
                using var request=new HttpRequestMessage(HttpMethod.Get,Url);
                request.Headers.Range=new RangeHeaderValue(f.Position,Math.Min(Size-1,f.Position+8388607));
                using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
                response.EnsureSuccessStatusCode();
                var range=response.Content.Headers.ContentRange;
                if(response.StatusCode==System.Net.HttpStatusCode.OK){f.SetLength(0);f.Position=0;}
                else if(range?.From!=f.Position || range.Length!=Size)throw new InvalidDataException();
                long before=f.Position;
                await using var stream=await response.Content.ReadAsStreamAsync(token);
                using var stall=CancellationTokenSource.CreateLinkedTokenSource(token);
                while(true)
                {
                    stall.CancelAfter(45000);
                    int n=await stream.ReadAsync(bytes,stall.Token);
                    if(n==0)break;
                    if(f.Position+n>Size)throw new InvalidDataException();
                    await f.WriteAsync(bytes.AsMemory(0,n),token);
                    int value=(int)(100*f.Position/Size);
                    if(value!=percent)progress.Report(percent=value);
                }
                if(f.Position<=before)throw new IOException();
            }
            f.Position=0;
            valid=Convert.ToHexString(await SHA256.HashDataAsync(f,token))==Digest;
        }
        if(!valid){File.Delete(temp);throw new InvalidDataException();}
        File.Move(temp,PathOnDisk,true);
        NeedsRepair=false;
    }
}
