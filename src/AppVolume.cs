using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace MoletteYTMusic
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    // Seuls GetState et GetProcessId servent, les autres entrées gardent l'ordre de la vtable.
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid param);
        [PreserveSig] int SetGroupingParam(IntPtr param, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
    }

    // Tout l'audio COM vit sur un seul thread. Le hook clavier se contente de déposer
    // des crans dans une file, pour ne jamais bloquer le clavier.
    sealed class AppVolume : IDisposable
    {
        const int eRender = 0;
        const int DEVICE_STATE_ACTIVE = 1;
        const int CLSCTX_ALL = 23;
        const int AudioSessionStateExpired = 2;
        const int RefreshIntervalMs = 1000;

        readonly string processName;
        readonly Dictionary<uint, bool> targetByPid = new Dictionary<uint, bool>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object gate = new object();
        readonly Thread thread;

        IMMDeviceEnumerator devices;
        List<ISimpleAudioVolume> volumes = new List<ISimpleAudioVolume>();
        float pendingDelta;
        volatile bool available;
        volatile bool running = true;

        public event Action<float> LevelChanged;

        public AppVolume(string processName)
        {
            this.processName = processName;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        // Vrai si l'app a une session audio ouverte (vérifié chaque seconde).
        public bool Available { get { return available; } }

        public void Nudge(float delta)
        {
            lock (gate) pendingDelta += delta;
            wake.Set();
        }

        public void Dispose()
        {
            running = false;
            wake.Set();
            thread.Join(500);
        }

        void Loop()
        {
            devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            int lastRefresh = Environment.TickCount - RefreshIntervalMs;

            while (running)
            {
                if (Environment.TickCount - lastRefresh >= RefreshIntervalMs)
                {
                    Refresh();
                    lastRefresh = Environment.TickCount;
                }

                float delta;
                lock (gate)
                {
                    delta = pendingDelta;
                    pendingDelta = 0;
                }
                if (delta != 0) Apply(delta);

                wake.WaitOne(RefreshIntervalMs);
            }
        }

        void Apply(float delta)
        {
            float current;
            if (volumes.Count == 0 || volumes[0].GetMasterVolume(out current) != 0)
            {
                Refresh();
                if (volumes.Count == 0 || volumes[0].GetMasterVolume(out current) != 0) return;
            }

            float level = (float)Math.Round(Math.Max(0f, Math.Min(1f, current + delta)) * 100) / 100f;
            Guid context = Guid.Empty;
            foreach (var volume in volumes) volume.SetMasterVolume(level, ref context);

            var handler = LevelChanged;
            if (handler != null) handler(level);
        }

        void Refresh()
        {
            var found = new List<ISimpleAudioVolume>();
            var seenPids = new HashSet<uint>();

            IMMDeviceCollection endpoints;
            if (devices.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out endpoints) == 0)
            {
                int endpointCount;
                endpoints.GetCount(out endpointCount);
                for (int d = 0; d < endpointCount; d++)
                {
                    IMMDevice endpoint;
                    if (endpoints.Item(d, out endpoint) != 0) continue;

                    Guid iid = typeof(IAudioSessionManager2).GUID;
                    object manager;
                    if (endpoint.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out manager) != 0) continue;

                    IAudioSessionEnumerator sessions;
                    if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) != 0) continue;

                    int sessionCount;
                    sessions.GetCount(out sessionCount);
                    for (int s = 0; s < sessionCount; s++)
                    {
                        IAudioSessionControl2 session;
                        if (sessions.GetSession(s, out session) != 0) continue;

                        int state;
                        uint pid;
                        session.GetState(out state);
                        session.GetProcessId(out pid);
                        if (state == AudioSessionStateExpired || pid == 0) continue;

                        seenPids.Add(pid);
                        if (IsTarget(pid)) found.Add((ISimpleAudioVolume)session);
                    }
                }
            }

            var gone = new List<uint>();
            foreach (var pid in targetByPid.Keys)
                if (!seenPids.Contains(pid)) gone.Add(pid);
            foreach (var pid in gone) targetByPid.Remove(pid);

            volumes = found;
            available = found.Count > 0;
        }

        bool IsTarget(uint pid)
        {
            bool isTarget;
            if (!targetByPid.TryGetValue(pid, out isTarget))
            {
                string path = Native.ProcessPath(pid);
                isTarget = path != null &&
                    string.Equals(Path.GetFileNameWithoutExtension(path), processName, StringComparison.OrdinalIgnoreCase);
                targetByPid[pid] = isTarget;
            }
            return isTarget;
        }
    }
}
