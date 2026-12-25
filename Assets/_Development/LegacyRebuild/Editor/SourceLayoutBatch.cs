using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
namespace CuteDefense.LegacyRebuild.Editor
{
    // One editor update per phase keeps MCP responsive between expensive scene operations.
    [InitializeOnLoad]
    public static class SourceLayoutBatch
    {
        static readonly List<string> log=new List<string>();
        static string[] names;static int index,phase;
        static SourceLayoutBatch(){EditorApplication.update-=Tick;}
        public static string Start()
        {
            if(names!=null)throw new Exception("Batch already running");
            names=Directory.GetFiles(LegacyBuilder.Output,"*_Rebuilt.unity").Select(Path.GetFileNameWithoutExtension).Select(n=>n.Replace("_Rebuilt","")).OrderBy(n=>n).ToArray();index=phase=0;log.Clear();
            EditorApplication.update+=Tick;Write("running");return "Queued "+names.Length+" source layouts";
        }
        static void Write(string status)=>File.WriteAllText(SourceLayoutBuilder.Docs+"/batch.json",LegacyJson.Write(new{status,index,phase,current=names!=null&&index<names.Length?names[index]:null,log}));
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            try
            {
                var n=names[index];log.Add(phase==0?SourceLayoutBuilder.Build(n):phase==1?SourceLayoutValidation.Run(n):SourceLayoutValidation.Runtime(n));
                if(++phase==3){phase=0;index++;}Write(index==names.Length?"complete":"running");
                if(index==names.Length){names=null;EditorApplication.update-=Tick;}
            }
            catch(Exception e){log.Add(e.ToString());Write("failed");names=null;EditorApplication.update-=Tick;}
        }
    }
}
