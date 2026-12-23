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
                else if(!(v is string || v is string[]))continue;
                copy.SetData(fmt,false,v);have=true;
            }
        }
        if(!have && CountClipboardFormats()!=0)return null;
        if(stash.original!=Native.GetClipboardSequenceNumber())return null;
        stash.snapshot=copy;return stash;
    }
    static MemoryStream IntValue(int value){return new MemoryStream(BitConverter.GetBytes(value));}
    void Return(uint expected){
        if(expected==original || Native.GetClipboardSequenceNumber()!=expected)return;
        try{
            if(snapshot!=null)Clipboard.SetDataObject(snapshot,true,1,20);
            else Clipboard.Clear();
        }catch{}
    }
    internal static async Task<string> ReadSelected(Focus f,bool all){
        ClipboardLease lease=Save();
        if(lease==null || !f.Still() || !Native.ModifiersUp() || lease.original!=Native.GetClipboardSequenceNumber())return null;
        if(!Native.EditKeys(all,true))return null;
        for(int i=0;i<32;i++){
            await Task.Delay(18);uint seq=Native.GetClipboardSequenceNumber();
            if(seq==lease.original)continue;
            if(!f.Still())return null;
            IntPtr owner=Native.GetClipboardOwner();uint pid;
            if(owner==IntPtr.Zero || Native.GetWindowThreadProcessId(owner,out pid)==0 || pid!=f.ProcessId)return null;
            try{
                if(!Clipboard.ContainsText())continue;
                var s=Clipboard.GetText();uint after=Native.GetClipboardSequenceNumber();
                if(after!=seq&&owner!=Native.GetClipboardOwner())return null;
                lease.Return(after);return s;
            }catch(ExternalException){}
        }
        return null;
    }
    internal static async Task<bool> Paste(Focus f,string text,bool all){
        var lease=Save();
        if(lease==null||!f.Still()||!Native.ModifiersUp() || lease.original!=Native.GetClipboardSequenceNumber())return false;
        var data=new DataObject();
        data.SetData(DataFormats.UnicodeText,true,Draft.Normalize(text).Replace("\n","\r\n"));
        data.SetData("CanIncludeInClipboardHistory",false,IntValue(0));
        data.SetData("CanUploadToCloudClipboard",false,IntValue(0));
        data.SetData(Excl,false,IntValue(1));
        Clipboard.SetDataObject(data,true,1,20);
        uint own=Native.GetClipboardSequenceNumber();
        bool ok=false;
        try{
            if(f.Still() && own==Native.GetClipboardSequenceNumber())ok=Native.EditKeys(all,false);
            if(ok)await Task.Delay(400);
        }finally{lease.Return(own);}
        return ok;
    }
    internal static async Task<Draft> Capture(Focus f,bool allowCompat){
        var d=await Editor.Read(f);
        if(d==null||!f.Still()||d.Mode!="compat")return d;
        if(!allowCompat || !f.IsChat)return null;
        var s=await ReadSelected(f,true);
        if(String.IsNullOrWhiteSpace(s)||!f.Still())return null;
        d.Full=d.Text=s;d.Selected=true;return d;
    }
    internal static async Task<bool> Apply(Focus f,Draft d,string english,bool allowCompat){
        if(!f.Still()||!Native.ModifiersUp()||!Draft.Safe(d.Text,english)||d.Text.IndexOf('\ufffc')>=0)return false;
        if(d.Mode=="native")return Editor.NativeApply(f.Handle,d,english,f.Still);
        if(!allowCompat)return false;
        var again=await Editor.Read(f);
        if(again==null||!f.Still()||!Native.ModifiersUp())return false;
        if(d.Mode=="compat"){
            if(again.Id!=d.Id || !f.IsChat)return false;
            var verify=await ReadSelected(f,false);
            if(verify!=d.Text)return false;
        }else if(!d.Same(again))return false;
        if(!await Paste(f,english,!d.Selected))return false;
        if(!f.Still())return true;
        if(d.Mode=="uia"){
            var after=await Editor.Read(f);
            return after==null || after.Id!=d.Id || (after.Full!=null && Draft.Normalize(after.Full).Contains(Draft.Normalize(english).Trim()));
        }
        return true;
    }
}
}
