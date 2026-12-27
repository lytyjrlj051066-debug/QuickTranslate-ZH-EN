using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace QuickZh {
internal static class ReadScreen {
    internal sealed class Unavailable : Exception {
        internal Unavailable():base("未找到 Windows 英语 OCR。可以手动输入英文，再按 Ctrl+Enter 翻译。"){}
    }
    internal static Task<string> Recognize(Bitmap input) {
        return Recognize(input,()=>OcrEngine.TryCreateFromLanguage(new Language("en-US")));
    }
    internal static async Task<string> Recognize(Bitmap input,Func<OcrEngine> create) {
        OcrEngine rec;
        try{rec=create();}catch(Exception){throw new Unavailable();}
        if(rec==null)throw new Unavailable();
        int maximum=Math.Min((int)OcrEngine.MaxImageDimension,3600);
        double factor=Math.Min(2.0,(maximum-28.0)/Math.Max(input.Width,input.Height));
        int w=Math.Max(1,(int)Math.Round(input.Width*factor)),h=Math.Max(1,(int)Math.Round(input.Height*factor));
        using(Bitmap b=new Bitmap(w+24,h+24,PixelFormat.Format32bppArgb)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(input.GetPixel(0,0));
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(input,new Rectangle(12,12,w,h),new Rectangle(0,0,input.Width,input.Height),GraphicsUnit.Pixel);
            }
            var raw=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] data=new byte[raw.Stride*raw.Height];
            try{Marshal.Copy(raw.Scan0,data,0,data.Length);}finally{b.UnlockBits(raw);}
            long sum=0;for(int i=0;i<data.Length;i+=16)sum+=data[i+1];
            bool invert=(sum*16L<data.Length*122L);
            if(invert) for(int i=0;i<data.Length;i+=4)for(int j=0;j<3;j++)data[i+j]=(byte)(255-data[i+j]);
            using(var frame=SoftwareBitmap.CreateCopyFromBuffer(data.AsBuffer(),BitmapPixelFormat.Bgra8,b.Width,b.Height,BitmapAlphaMode.Ignore)){
                var rr=await rec.RecognizeAsync(frame);
                List<string> lines=new List<string>();string segment=""; double lastBottom=0,lastHeight=0;
                foreach(var l in rr.Lines){
                    if(l.Words.Count==0)continue;
                    string s=l.Text.Trim(); if(s.Length==0)continue;
                    double top=l.Words.Min(x=>x.BoundingRect.Y);
                    double bottom=l.Words.Max(x=>x.BoundingRect.Bottom);
                    double height=Math.Max(1,bottom-top);
                    if(segment.Length!=0 && (top-lastBottom>Math.Max(height,lastHeight)*1.08 || Regex.IsMatch(s,@"^(?:[•▪►]|[0-9]{1,2}[.)]\s)") || (Regex.IsMatch(segment,@"[.!?][""')]*$") && Char.IsUpper(s[0])))){
                        lines.Add(segment);segment="";
                    }
                    if(segment.Length>0 && segment.EndsWith("-") && Char.IsLower(s[0]))segment=segment.Substring(0,segment.Length-1);
                    else if(segment.Length>0)segment+=" ";
                    segment+=s;lastBottom=bottom;lastHeight=height;
                }
                if(segment.Length>0)lines.Add(segment);
                return Regex.Replace(String.Join("\r\n",lines),@"\s+([,.!?;:])","$1").Trim();
            }
        }
    }
}
}
