using System.Drawing;

namespace DualSenseWheel;

public static class Program
{
    static string MicMemory => Path.Combine(AppContext.BaseDirectory, "muted-by-wheel.json");

    [STAThread]
    public static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        switch (args)
        {
            case ["--demo", var folder]: Demo.Run(folder); return 0;
            case ["--compare", var folder]: Demo.Run(Path.Combine(folder, "soft"), 0); Demo.Run(Path.Combine(folder, "line"), 1); return 0;
            case ["--promo", var folder]: Promo.Run(folder); return 0;
            case ["--check", var folder]: return Checks.Overlay(folder);
            case ["--mic-check"]: return Checks.Mics();
            case ["--pad-check"]: return Checks.Pad();
        }
        using var exit = new EventWaitHandle(false, EventResetMode.AutoReset, "DualSenseWheel.Exit");
        if (args.Contains("--exit")) { exit.Set(); return 0; }
        bool sim = args.Contains("--sim");
        using var once = new Mutex(true, "DualSenseWheel.Running", out bool first);
        if (!first) { MessageBox.Show("The wheel is already running. Look for its icon by the clock.", "DualSense Wheel"); return 1; }

        exit.Reset();
        Log.Start();
        Native.timeBeginPeriod(1);
        var wake = new AutoResetEvent(false);
        using IPad pad = sim ? new Simulator(wake) : new UsbPad(wake);
        var form = pad as Simulator;
        nint formHandle = form?.Handle ?? 0;
        var app = new App(pad, sim ? () => new FakeMics() : () => new WindowsMics(), sim ? null : MicMemory, wake,
            sim ? () => Native.GetForegroundWindow() == formHandle ? formHandle : 0 : null);

        Exception? failure = null;
        var loop = new Thread(() =>
        {
            try { app.Run(); }
            catch (Exception e) { failure = e; Log.Write(e.ToString()); }
            Application.Exit();
        }) { Name = "wheel" };
        loop.SetApartmentState(ApartmentState.STA);
        loop.Start();

        using var icon = Tray(app);
        ThreadPool.RegisterWaitForSingleObject(exit, (_, _) => app.Quit(), null, -1, true);
        if (form != null) { form.FormClosed += (_, _) => app.Quit(); form.Show(); }
        Application.Run();
        icon.Visible = false;
        app.Quit();
        loop.Join(3000);
        if (failure == null) return 0;
        MessageBox.Show("The wheel stopped: " + failure.Message + "\n\nDetails are in last-run.log.", "DualSense Wheel");
        return 1;
    }

    static NotifyIcon Tray(App app)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Exit DualSense Wheel", null, (_, _) => app.Quit());
        using var art = Art.Icon(4, 32);
        return new NotifyIcon { Icon = Icon.FromHandle(art.GetHicon()), Text = "DualSense Wheel", ContextMenuStrip = menu, Visible = true };
    }
}
