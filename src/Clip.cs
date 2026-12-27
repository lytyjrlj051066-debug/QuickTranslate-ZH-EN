using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuickZh {
internal sealed class ClipboardLease {
    uint original;
    DataObject snapshot;
    [DllImport("user32.dll")]static extern int CountClipboardFormats();
    const string Excl="ExcludeClipboardContentFromMonitorProcessing";
    public static ClipboardLease Save(){
        var stash=new ClipboardLease();
        stash.original=Native.GetClipboardSequenceNumber();
        var data=Clipboard.GetDataObject();
        if(data==null)return CountClipboardFormats()==0?stash:null;
        var copy=new DataObject();
        bool have=false;
        foreach(var fmt in data.GetFormats(false)){
            if(fmt==DataFormats.UnicodeText || fmt==DataFormats.Text || fmt==DataFormats.Html || fmt==DataFormats.Rtf ||
               fmt==DataFormats.CommaSeparatedValue || fmt==DataFormats.FileDrop || fmt==DataFormats.Bitmap || fmt=="PNG" ||
               fmt==DataFormats.Dib || fmt=="Preferred DropEffect" || fmt=="CanIncludeInClipboardHistory" || fmt=="CanUploadToCloudClipboard" || fmt==Excl){
                var v=data.GetData(fmt,false);
                if(v is MemoryStream){var ms=(MemoryStream)v;if(ms.Length>24000000)return null;v=new MemoryStream(ms.ToArray());}
                else if(v is Image){var img=(Image)v;if(img.Width*(long)img.Height>7500000)return null;v=new Bitmap(img);}
                else if(!(v is string || v is string[]))return null;
                copy.SetData(fmt,false,v);have=true;
            }else if(fmt!="Locale" && fmt!="OEMText")return null;
        }
        if(!have && CountClipboardFormats()!=0)return null;
        if(stash.original!=Native.GetClipboardSequenceNumber())return null;
        stash.snapshot=copy;return stash;
    }
    static MemoryStream IntValue(int value){return new MemoryStream(BitConverter.GetBytes(value));}
    void Return(uint expected){
        if(!CanRestore(original,expected,Native.GetClipboardSequenceNumber()))return;
        try{
            if(snapshot!=null)Clipboard.SetDataObject(snapshot,true,1,20);
            else Clipboard.Clear();
        }catch{}
    }
    internal static bool CanRestore(uint old,uint own,uint current){return old!=own&&own==current;}
    static async Task<WriteStatus> Paste(Focus f,Draft d,string text,System.Threading.CancellationToken token){
        var lease=Save();
        if(lease==null||!f.Still()||!Native.ModifiersUp()||lease.original!=Native.GetClipboardSequenceNumber())return WriteStatus.Skipped;
        var data=new DataObject();
        data.SetData(DataFormats.UnicodeText,true,Draft.Normalize(text).Replace("\n","\r\n"));
        data.SetData("CanIncludeInClipboardHistory",false,IntValue(0));
        data.SetData("CanUploadToCloudClipboard",false,IntValue(0));
        data.SetData(Excl,false,IntValue(1));
        if(!d.Same(await Editor.Read(f,false)) || token.IsCancellationRequested || !f.Still() ||
           !Native.ModifiersUp() || lease.original!=Native.GetClipboardSequenceNumber())return WriteStatus.Skipped;
        Clipboard.SetDataObject(data,true,1,20);
        uint own=Native.GetClipboardSequenceNumber();
        bool issued=false;
        try{
            if(!CanRestore(lease.original,own,Native.GetClipboardSequenceNumber()))return WriteStatus.Skipped;
            if(Clipboard.GetText()!=Draft.Normalize(text).Replace("\n","\r\n")){own=lease.original;return WriteStatus.Skipped;}
            if(token.IsCancellationRequested||!f.Still()||own!=Native.GetClipboardSequenceNumber())return WriteStatus.Skipped;
            issued=true;
            if(!Native.PasteKeys())return WriteStatus.Uncertain;
            await Task.Delay(400);
            if(!f.Still()||token.IsCancellationRequested)return WriteStatus.Uncertain;
            var after=await Editor.Read(f);
            return f.Still() && d.VerifiedAfter(after,text)?WriteStatus.Verified:WriteStatus.Uncertain;
        }catch{return issued?WriteStatus.Uncertain:WriteStatus.Skipped;}
        finally{lease.Return(own);}
    }
    internal static bool MayApply(Draft d,string english,Options options,bool canceled){
        return !canceled && d!=null && d.Known && !options.Preview && (d.Selected||options.AllowWhole) &&
            (d.Mode=="native" || (d.Mode=="uia" && d.Selected && options.AllowCompat)) && Draft.Safe(d.Text,english);
    }
    internal static async Task<WriteStatus> Apply(Focus f,Draft d,string english,Options options,System.Threading.CancellationToken token){
        if(!MayApply(d,english,options,token.IsCancellationRequested)||!f.Still()||!Native.ModifiersUp())return WriteStatus.Skipped;
        if(!d.Same(await Editor.Read(f,options.AllowWhole))||token.IsCancellationRequested||!f.Still()||!Native.ModifiersUp())return WriteStatus.Skipped;
        if(d.Mode=="native"){
            try{
                bool ok=Editor.NativeApply(f.Handle,d,english,()=>!token.IsCancellationRequested&&f.Still()&&Native.ModifiersUp());
                return ok?WriteStatus.Verified:WriteStatus.Uncertain;
            }catch{return WriteStatus.Uncertain;}
        }
        return await Paste(f,d,english,token);
    }
}
}
