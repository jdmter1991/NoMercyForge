using System.Diagnostics;
namespace Forge.Core;

/// <summary>Use a user-selected PAC Editor for formats beyond the reviewed discs.</summary>
public static class PacEditor
{
    public static byte[] Run(string editor,string archive,string? member,CancellationToken cancel)
    {
        editor=Path.GetFullPath(editor);
        archive=Path.GetFullPath(archive);
        if(!File.Exists(editor) || !Path.GetFileName(editor).Equals("pac_CMD.exe",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select your trusted copy of pac_CMD.exe.");
        if(!File.Exists(archive))throw new FileNotFoundException("Choose a local archive.");
        string tmp=Directory.CreateTempSubdirectory("ForgePAC-").FullName;
        try{
            var info=new ProcessStartInfo(editor){WorkingDirectory=Path.GetDirectoryName(editor)!,
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true};
            string result=Path.Combine(tmp,member==null?"index.txt":"model.pac");
            foreach(string arg in new[]{"--input",archive,"--task",member==null?"list":"extract","--outputfile",result})
                info.ArgumentList.Add(arg);
            if(member!=null){
                if(member.Length==0 || member.Length>512 || member.StartsWith('-') || member.Contains("..") || member.Any(char.IsControl))
                    throw new ArgumentException("Invalid member name");
                info.ArgumentList.Add("--targetfile");
                info.ArgumentList.Add(member);
            }
            using var process=Process.Start(info)??throw new IOException("PAC Editor could not start.");
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            try{process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();}
            catch(OperationCanceledException){if(!process.HasExited)process.Kill(true);throw;}
            if(process.ExitCode!=0 || !File.Exists(result) || new FileInfo(result).Length is <=0 or >8388608)
                throw new InvalidDataException("PAC Editor returned no usable output. Check the archive and member name. Maximum output is 8 MiB.");
            return File.ReadAllBytes(result);
        }finally{Directory.Delete(tmp,true);}
    }
}
