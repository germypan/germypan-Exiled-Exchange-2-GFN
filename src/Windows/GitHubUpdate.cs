using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Gfn;

internal static class GitHubUpdate
{
    const string Repo="germypan/germypan-Exiled-Exchange-2-GFN";
    const string Latest="https://api.github.com/repos/"+Repo+"/releases/latest";
    const int Limit=400*1024*1024;
    internal sealed record Release(Version Version, Uri Archive, long Size, string Digest);
    internal sealed record Pending(Version Version,string FileName,string Digest);
    static readonly HttpClient Http=new() { Timeout=TimeSpan.FromMinutes(8) };

    internal static Release? Parse(JsonElement json,Version current)
    {
        if(json.GetProperty("draft").GetBoolean() || json.GetProperty("prerelease").GetBoolean()) return null;
        var tag=json.GetProperty("tag_name").GetString();
        if(tag==null || !Regex.IsMatch(tag,@"^v[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Version.TryParse(tag[1..],out var version) || version.ToString(3)!=tag[1..])
            throw new InvalidDataException("Invalid release version.");
        if(version<=new Version(current.Major,current.Minor,current.Build)) return null;
        var zip=$"OrbScope-{version}-win-x64.zip";
        var asset=json.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()==zip);
        return Asset(asset,tag,zip,version);
    }

    internal static Release? Rolling(JsonElement json,Version current)
    {
        if(json.GetProperty("draft").GetBoolean() || !json.GetProperty("prerelease").GetBoolean() ||
           json.GetProperty("tag_name").GetString()!="rolling") return null;
        Release? newest=null;
        foreach(var asset in json.GetProperty("assets").EnumerateArray())
        {
            var name=asset.GetProperty("name").GetString()??"";
            var match=Regex.Match(name,@"^OrbScope-(\d+\.\d+\.\d+\.\d+)-win-x64\.zip\z");
            if(!match.Success || !Version.TryParse(match.Groups[1].Value,out var v) || v.Revision<=0 ||
               v.ToString(3)!=current.ToString(3) || v<=current || (newest!=null && v<=newest.Version)) continue;
            newest=Asset(asset,"rolling",name,v);
        }
        return newest;
    }

    static Release Asset(JsonElement asset,string tag,string zip,Version version)
    {
        var url=$"https://github.com/{Repo}/releases/download/{tag}/{zip}";
        var size=asset.GetProperty("size").GetInt64();
        var digest=asset.GetProperty("digest").GetString();
        if(asset.GetProperty("browser_download_url").GetString()!=url || size is <=0 or >Limit ||
           digest==null || !Regex.IsMatch(digest,@"^sha256:[a-f0-9]{64}\z"))
            throw new InvalidDataException("Invalid release asset.");
        return new(version,new Uri(url),size,digest[7..]);
    }

    static async Task Fetch(Uri uri,Stream output,long limit,CancellationToken token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,uri);
        request.Headers.UserAgent.ParseAdd("OrbScope/"+typeof(GitHubUpdate).Assembly.GetName().Version!.ToString(3));
        using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        if(response.RequestMessage?.RequestUri?.Scheme!="https" || response.Content.Headers.ContentLength>limit)
            throw new InvalidDataException();
        await using var stream=await response.Content.ReadAsStreamAsync(token);
        await Copy(stream,output,limit,token);
    }

    static async Task Copy(Stream source,Stream target,long remaining,CancellationToken token)
    {
        var buffer=new byte[81920];
        int n;
        while((n=await source.ReadAsync(buffer,token))!=0)
        {
            if((remaining-=n)<0) throw new InvalidDataException();
            await target.WriteAsync(buffer.AsMemory(0,n),token);
        }
    }

    internal static async Task<Pending?> Prepare(string target,Version current,CancellationToken token,bool rolling=false)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        token=timeout.Token;
        using var data=new MemoryStream();
        await Fetch(new Uri(Latest),data,2*1024*1024,token);
        using var json=JsonDocument.Parse(data.ToArray());
        var release=Parse(json.RootElement,current);
        if(release==null && rolling)
        {
            using var channel=new MemoryStream();
            try { await Fetch(new Uri($"https://api.github.com/repos/{Repo}/releases/tags/rolling"),channel,2*1024*1024,token); }
            catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound) { return null; }
            using var info=JsonDocument.Parse(channel.ToArray());
            release=Rolling(info.RootElement,current);
        }
        if(release==null) return null;
        if(!string.Equals(Path.GetFileName(target),"OrbScope.exe",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
        string stage=target+"."+Guid.NewGuid().ToString("N")+".next.exe";
        try
        {
            await using var zip=new FileStream(stage+".zip",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,
                81920,FileOptions.Asynchronous|FileOptions.DeleteOnClose);
            await Fetch(release.Archive,zip,release.Size,token);
            zip.Position=0;
            if(zip.Length!=release.Size || Convert.ToHexString(await SHA256.HashDataAsync(zip,token))!=release.Digest.ToUpperInvariant())
                throw new InvalidDataException("ZIP checksum mismatch.");
            zip.Position=0;
            using var archive=new ZipArchive(zip,ZipArchiveMode.Read,true);
            var manifest=archive.GetEntry("SHA256SUMS.txt")??throw new InvalidDataException();
            if(manifest.Length>512) throw new InvalidDataException();
            using var reader=new StreamReader(manifest.Open());
            var match=Regex.Match((await reader.ReadToEndAsync(token)).Trim(),@"^([a-fA-F0-9]{64})  OrbScope\.exe\z");
            if(!match.Success) throw new InvalidDataException();
            var exe=archive.GetEntry("OrbScope.exe")??throw new InvalidDataException();
            if(exe.Length is <=0 or >Limit) throw new InvalidDataException();
            await using(var file=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            await using(var source=exe.Open()) await Copy(source,file,exe.Length,token);
            var digest=match.Groups[1].Value.ToUpperInvariant();
            var expectedVersion=release.Version.Revision<0?release.Version+".0":release.Version.ToString();
            if(Hash(stage)!=digest || FileVersionInfo.GetVersionInfo(stage).FileVersion!=expectedVersion)
                throw new InvalidDataException("Invalid executable.");
            return new(release.Version,stage,digest);
        }
        catch { Discard(stage); throw; }
    }

    static string Hash(string path)
    {
        using var stream=File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    internal static void Discard(string file)
    {
        try { File.Delete(file); } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }

    // The running image can be renamed on Windows. The next launch uses the
    // verified replacement. The UI decides whether to restart after shutdown.
    internal static void Apply(string target, Pending pending)
    {
        var marker=Path.Combine(Path.GetDirectoryName(target)!,"OrbScope.sha256");
        var managed=File.Exists(marker);
        var manifest=Path.Combine(Path.GetDirectoryName(target)!,"SHA256SUMS.txt");
        string? status=managed ? marker : File.Exists(manifest) ? manifest : null;
        if(Hash(pending.FileName)!=pending.Digest) throw new InvalidDataException();
        if(status!=null && !File.ReadAllText(status).Trim().Equals(Hash(target)+(managed?"":"  OrbScope.exe"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original file changed.");
        var backup=target+".previous";
        // Keep one last working version. Do not overwrite an unrelated file.
        if(File.Exists(backup) && (File.GetAttributes(backup).HasFlag(FileAttributes.ReparsePoint) ||
            FileVersionInfo.GetVersionInfo(backup).ProductName!="OrbScope")) throw new IOException("Backup path in use.");
        var temp=pending.FileName+".sha256";
        try
        {
            if(status!=null) File.WriteAllText(temp,pending.Digest+(managed?"":"  OrbScope.exe"));
            File.Replace(pending.FileName,target,backup);
            try
            {
                if(status!=null) File.Move(temp,status,true);
            }
            catch
            {
                File.Replace(backup,target,null);
                throw;
            }
        }
        finally { Discard(temp); }
    }
}
