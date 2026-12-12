using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class WatcherWindow
{
    // The DWM accent surface needs transparent black in the client area.
    // WinForms draws labels on the black form. Custom GDI+ buffers need zero alpha too.
    bool acrylicActive;
    internal static bool ClearGlass(Form form, Graphics g) {
        var watcher=form as WatcherWindow;
        if(watcher==null || !watcher.acrylicActive)return false;
        g.Clear(Color.FromArgb(0,0,0,0));
        return true;
    }

    static bool EffectsAvailable() {
        if(SystemInformation.HighContrast)return false;
        try {
            return new Windows.UI.ViewManagement.UISettings().AdvancedEffectsEnabled;
        } catch(COMException){return false;}
          catch(UnauthorizedAccessException){return false;}
          catch(TypeLoadException){return false;}
          catch(MissingMethodException){return false;}
    }

    void ConfigureGlass(Color[] palette) {
        bool enable=Glass && glassSource==GlassSource.Live && EffectsAvailable();

        if(enable)acrylicActive=ApplyAcrylic(Handle,true);
        else if(acrylicActive){
            ApplyAcrylic(Handle,false);
            acrylicActive=false;
        }
        // Apply alpha only to the backdrop. Keep the foreground opaque even
        // when Windows disables effects and the solid palette is used.
        if(acrylicActive)palette[0]=Color.Black;
    }
    // System notifications affect native glass and wallpaper, never a saved image.
    bool NeedsSystemGlass { get { return Glass && glassSource!=GlassSource.Image; } }
    bool glassUpdatePending;
    void QueueGlassUpdate(){
        if(glassUpdatePending || !NeedsSystemGlass || IsDisposed || Disposing || !IsHandleCreated)return;
        glassUpdatePending=true;
        BeginInvoke((MethodInvoker)delegate{
            glassUpdatePending=false;
            if(!IsDisposed && !Disposing && NeedsSystemGlass && IsHandleCreated)ApplyAppearance();
        });
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AccentPolicy { public int State, Flags; public uint GradientColor; public int Animation; }
    [StructLayout(LayoutKind.Sequential)]
    struct CompositionData { public int Attribute; public IntPtr Data; public UIntPtr Size; }
    [DllImport("user32.dll")]
    static extern bool SetWindowCompositionAttribute(IntPtr handle, ref CompositionData data);

    static bool ApplyAcrylic(IntPtr handle,bool enabled) {
        const int accentEnableAcrylicBlurBehind=4, windowAccentPolicy=19;
        // AABBGGRR, 70% dark charcoal over a live, compositor-blurred background.
        var policy=new AccentPolicy { State=enabled?accentEnableAcrylicBlurBehind:0, GradientColor=enabled?0xB3282424u:0u };
        int size=Marshal.SizeOf(policy);
        var buffer=Marshal.AllocHGlobal(size);
        try {
            Marshal.StructureToPtr(policy,buffer,false);
            var data=new CompositionData { Attribute=windowAccentPolicy, Data=buffer, Size=(UIntPtr)size };
            return SetWindowCompositionAttribute(handle,ref data);
        } catch(EntryPointNotFoundException){ return false; }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}
