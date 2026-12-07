using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

// Read compositor frames without asking the source window to paint into a device context.
internal sealed class WindowFrames : IDisposable {
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface CaptureFactory { void CreateForWindow(IntPtr window,ref Guid iid,out IntPtr item); }
    [ComImport, Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface BufferAccess { void GetBuffer(out IntPtr data,out uint length); }
    [DllImport("d3d11")]static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,IntPtr levels,uint count,uint sdk,out IntPtr device,out int level,out IntPtr context);
    [DllImport("d3d11")]static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr device);
    static IDirect3DDevice CreateDevice(){
        IntPtr device=IntPtr.Zero,context=IntPtr.Zero,dxgi=IntPtr.Zero,inspectable=IntPtr.Zero;
        try {
            int level;
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out device,out level,out context));
            var iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref iid,out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out inspectable));
            return (IDirect3DDevice)Marshal.GetObjectForIUnknown(inspectable);
        } finally {foreach(var p in new[]{inspectable,dxgi,context,device})if(p!=IntPtr.Zero)Marshal.Release(p);}
    }
    sealed class Source : IDisposable {
        internal Direct3D11CaptureFramePool pool;
        internal GraphicsCaptureSession session;
        internal Bitmap last;
        internal Windows.Graphics.SizeInt32 size;
        internal volatile bool closed;
        GraphicsCaptureItem item;
        internal Source(IntPtr window,IDirect3DDevice device){
            var factory=(CaptureFactory)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
            var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr ptr;factory.CreateForWindow(window,ref iid,out ptr);
            try{item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);}finally{Marshal.Release(ptr);}
            try{
                item.Closed+=Closed;size=item.Size;
                pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);
                session=pool.CreateCaptureSession(item);
                session.IsCursorCaptureEnabled=false;
                session.StartCapture();
            }catch{Dispose();throw;}
        }
        void Closed(GraphicsCaptureItem sender,object args){closed=true;}
        static SoftwareBitmap CopySurface(IDirect3DSurface surface){
            var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(surface);
            try{
                var done=new System.Threading.Tasks.TaskCompletionSource<bool>();
                op.Completed=(sender,status)=>done.TrySetResult(true);
                if(!done.Task.Wait(1500)){op.Cancel();throw new TimeoutException();}
                return op.GetResults();
            }finally{if(op.Status!=Windows.Foundation.AsyncStatus.Started)op.Close();}
        }
        internal Bitmap Read(IDirect3DDevice device){
            using(var frame=pool.TryGetNextFrame()){
                if(frame==null)return last;
                var content=frame.ContentSize;
                if(content.Width<1 || content.Height<1)return null;
                if(content.Width!=size.Width || content.Height!=size.Height){
                    size=content;pool.Recreate(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);return null;
                }
                using(var image=CopySurface(frame.Surface))
                using(var buffer=image.LockBuffer(BitmapBufferAccessMode.Read))
                using(var reference=buffer.CreateReference()){
                    IntPtr pixels;uint length;
                    ((BufferAccess)(object)reference).GetBuffer(out pixels,out length);
                    var plane=buffer.GetPlaneDescription(0);
                    using(var view=new Bitmap(image.PixelWidth,image.PixelHeight,plane.Stride,PixelFormat.Format32bppRgb,IntPtr.Add(pixels,plane.StartIndex))){
                        if(last==null || last.Size!=view.Size){
                            if(last!=null)last.Dispose();
                            last=new Bitmap(view.Width,view.Height,PixelFormat.Format32bppRgb);
                        }
                        using(var copy=Graphics.FromImage(last))copy.DrawImageUnscaled(view,0,0);
                    }
                }
            }
            return last;
        }
        public void Dispose(){if(item!=null)item.Closed-=Closed;if(session!=null)session.Dispose();if(pool!=null)pool.Dispose();if(last!=null)last.Dispose();}
    }
    IDirect3DDevice device;
    readonly Dictionary<IntPtr,Source> sources=new Dictionary<IntPtr,Source>();
    internal void Retain(List<IntPtr> windows){
        foreach(var key in new List<IntPtr>(sources.Keys))
            if(!windows.Contains(key)||sources[key].closed){sources[key].Dispose();sources.Remove(key);}
    }
    internal Bitmap Read(IntPtr window){
        if(device==null)device=CreateDevice();
        Source source;
        if(!sources.TryGetValue(window,out source)){source=new Source(window,device);sources.Add(window,source);}
        return source.Read(device);
    }
    public void Dispose(){Retain(new List<IntPtr>());if(device!=null){device.Dispose();device=null;}}
}
