using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    // Safe runtime P/Invoke into Android NDK libandroid.so (ASensorManager) for hardware Gyroscope 3D camera aim.
    // Zero hard dependency: cleanly reports unavailable on Desktop PC / devices without a gyroscope.
    public static class AndroidGyroProvider
    {
        private const int ASENSOR_TYPE_GYROSCOPE = 4;
        private const int ASENSOR_TYPE_GYROSCOPE_UNCALIBRATED = 16;
        private const int ALOOPER_PREPARE_ALLOW_NON_CALLBACKS = 1;
        private const int ASensorEventSizeBytes = 104; // Android NDK sizeof(ASensorEvent) on ARM64 & ARMv7

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetInstanceDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetInstanceForPackageDelegate([MarshalAs(UnmanagedType.LPUTF8Str)] string packageName);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetDefaultSensorDelegate(IntPtr manager, int type);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr LooperPrepareDelegate(int opts);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr CreateEventQueueDelegate(IntPtr manager, IntPtr looper, int ident, IntPtr callback, IntPtr data);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int DestroyEventQueueDelegate(IntPtr manager, IntPtr queue);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EnableSensorDelegate(IntPtr queue, IntPtr sensor);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int DisableSensorDelegate(IntPtr queue, IntPtr sensor);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SetEventRateDelegate(IntPtr queue, IntPtr sensor, int usec);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate nint GetEventsDelegate(IntPtr queue, IntPtr events, nuint count);

        private static readonly object _lock = new object();
        private static bool _probed;
        private static bool _available;
        private static string _status = "idle";

        private static IntPtr _libHandle;
        private static GetInstanceDelegate _fnGetInstance;
        private static GetInstanceForPackageDelegate _fnGetInstanceForPkg;
        private static GetDefaultSensorDelegate _fnGetDefaultSensor;
        private static LooperPrepareDelegate _fnLooperPrepare;
        private static CreateEventQueueDelegate _fnCreateQueue;
        private static DestroyEventQueueDelegate _fnDestroyQueue;
        private static EnableSensorDelegate _fnEnableSensor;
        private static DisableSensorDelegate _fnDisableSensor;
        private static SetEventRateDelegate _fnSetEventRate;
        private static GetEventsDelegate _fnGetEvents;

        private static Thread _pollThread;
        private static volatile bool _running;

        // Accumulated angular deltas in radians since last ConsumeLookDelta()
        private static float _accX;
        private static float _accY;
        private static float _accZ;

        public static bool IsAvailable => _available;
        public static bool IsRunning => _running;
        public static string StatusSummary => _status;

        public static void EnsureRunning(bool wantEnabled)
        {
            if (!wantEnabled)
            {
                if (_running)
                    Stop();
                return;
            }

            if (_running)
                return;

            if (!EnsureNativeSymbols())
                return;

            lock (_lock)
            {
                if (_running)
                    return;

                _running = true;
                _accX = _accY = _accZ = 0f;
                _pollThread = new Thread(PollLoop)
                {
                    Name = "UniversalKbmBridge.Gyro",
                    IsBackground = true
                };
                _pollThread.Start();
            }
        }

        public static void Stop()
        {
            _running = false;
            Thread t;
            lock (_lock)
            {
                t = _pollThread;
                _pollThread = null;
                _accX = _accY = _accZ = 0f;
            }
            try
            {
                t?.Join(180);
            }
            catch
            {
                // Safe shutdown
            }
            if (_available)
                _status = "standby";
        }

        public static void ConsumeLookDelta(BridgeConfig cfg, out float lookDx, out float lookDy)
        {
            lookDx = 0f;
            lookDy = 0f;

            if (cfg == null || !cfg.EnableGyroLook || !_running)
                return;

            float rx, ry, rz;
            lock (_lock)
            {
                rx = _accX;
                ry = _accY;
                rz = _accZ;
                _accX = _accY = _accZ = 0f;
            }

            if (rx == 0f && ry == 0f && rz == 0f)
                return;

            // Default landscape phone mapping:
            //   Device X axis = horizontal yaw (turning left/right)
            //   Device Y axis = vertical pitch (tilting up/down)
            // SwapAxes supports tablets whose natural orientation is landscape.
            float yawRad = cfg.GyroSwapAxes ? ry : rx;
            float pitchRad = cfg.GyroSwapAxes ? rx : ry;

            // Deadzone in radians per frame (~0.0004 rad at 60Hz for 0.025 rad/s tremor filter)
            float dz = Math.Max(0f, cfg.GyroDeadzone) * (1f / 60f);
            if (MathF.Abs(yawRad) < dz) yawRad = 0f;
            if (MathF.Abs(pitchRad) < dz) pitchRad = 0f;

            if (yawRad == 0f && pitchRad == 0f)
                return;

            // Convert radians -> virtual mouse pixels (~380 px per radian at 1.0x)
            float pxScale = 380f * Math.Clamp(cfg.GyroSensitivity, 0.10f, 4.0f);
            float dx = -yawRad * pxScale;
            float dy = -pitchRad * pxScale * cfg.VerticalSensitivityMultiplier;

            if (cfg.GyroInvertX) dx = -dx;
            if (cfg.GyroInvertY || cfg.InvertY) dy = -dy;

            lookDx = dx;
            lookDy = dy;
        }

        private static bool EnsureNativeSymbols()
        {
            if (_probed)
                return _available;

            _probed = true;
            _available = false;

            if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsLinux())
            {
                _status = "n/a (non-Android)";
                return false;
            }

            try
            {
                if (!NativeLibrary.TryLoad("libandroid.so", out _libHandle)
                    && !NativeLibrary.TryLoad("android", out _libHandle))
                {
                    _status = "n/a (no libandroid.so)";
                    return false;
                }

                static T LoadFn<T>(IntPtr lib, string name) where T : Delegate
                {
                    return NativeLibrary.TryGetExport(lib, name, out IntPtr ptr)
                        ? Marshal.GetDelegateForFunctionPointer<T>(ptr)
                        : null;
                }

                _fnGetInstance = LoadFn<GetInstanceDelegate>(_libHandle, "ASensorManager_getInstance");
                _fnGetInstanceForPkg = LoadFn<GetInstanceForPackageDelegate>(_libHandle, "ASensorManager_getInstanceForPackage");
                _fnGetDefaultSensor = LoadFn<GetDefaultSensorDelegate>(_libHandle, "ASensorManager_getDefaultSensor");
                _fnLooperPrepare = LoadFn<LooperPrepareDelegate>(_libHandle, "ALooper_prepare");
                _fnCreateQueue = LoadFn<CreateEventQueueDelegate>(_libHandle, "ASensorManager_createEventQueue");
                _fnDestroyQueue = LoadFn<DestroyEventQueueDelegate>(_libHandle, "ASensorManager_destroyEventQueue");
                _fnEnableSensor = LoadFn<EnableSensorDelegate>(_libHandle, "ASensorEventQueue_enableSensor");
                _fnDisableSensor = LoadFn<DisableSensorDelegate>(_libHandle, "ASensorEventQueue_disableSensor");
                _fnSetEventRate = LoadFn<SetEventRateDelegate>(_libHandle, "ASensorEventQueue_setEventRate");
                _fnGetEvents = LoadFn<GetEventsDelegate>(_libHandle, "ASensorEventQueue_getEvents");

                bool ok = (_fnGetInstanceForPkg != null || _fnGetInstance != null)
                    && _fnGetDefaultSensor != null
                    && _fnLooperPrepare != null
                    && _fnCreateQueue != null
                    && _fnEnableSensor != null
                    && _fnGetEvents != null;

                _available = ok;
                _status = ok ? "ready" : "n/a (symbols missing)";
                return ok;
            }
            catch (Exception ex)
            {
                _available = false;
                _status = $"err ({ex.GetType().Name})";
                return false;
            }
        }

        private static void PollLoop()
        {
            IntPtr mgr = IntPtr.Zero;
            IntPtr sensor = IntPtr.Zero;
            IntPtr queue = IntPtr.Zero;
            IntPtr buffer = IntPtr.Zero;
            const int batchCount = 16;

            try
            {
                IntPtr looper = _fnLooperPrepare(ALOOPER_PREPARE_ALLOW_NON_CALLBACKS);
                if (looper == IntPtr.Zero)
                {
                    _status = "err (ALooper)";
                    _running = false;
                    return;
                }

                if (_fnGetInstanceForPkg != null)
                    mgr = _fnGetInstanceForPkg("app.com.tmlpocket");
                if (mgr == IntPtr.Zero && _fnGetInstance != null)
                    mgr = _fnGetInstance();

                if (mgr == IntPtr.Zero)
                {
                    _status = "err (SensorMgr)";
                    _running = false;
                    return;
                }

                sensor = _fnGetDefaultSensor(mgr, ASENSOR_TYPE_GYROSCOPE);
                int activeType = ASENSOR_TYPE_GYROSCOPE;
                if (sensor == IntPtr.Zero)
                {
                    sensor = _fnGetDefaultSensor(mgr, ASENSOR_TYPE_GYROSCOPE_UNCALIBRATED);
                    activeType = ASENSOR_TYPE_GYROSCOPE_UNCALIBRATED;
                }

                if (sensor == IntPtr.Zero)
                {
                    _available = false;
                    _status = "no hardware gyro";
                    _running = false;
                    return;
                }

                queue = _fnCreateQueue(mgr, looper, 1, IntPtr.Zero, IntPtr.Zero);
                if (queue == IntPtr.Zero)
                {
                    _status = "err (EventQueue)";
                    _running = false;
                    return;
                }

                if (_fnEnableSensor(queue, sensor) < 0)
                {
                    _status = "err (Enable)";
                    _running = false;
                    return;
                }

                _fnSetEventRate?.Invoke(queue, sensor, 10000); // 100 Hz
                buffer = Marshal.AllocHGlobal(ASensorEventSizeBytes * batchCount);
                _status = activeType == ASENSOR_TYPE_GYROSCOPE ? "ACTIVE (100Hz)" : "ACTIVE (uncal)";

                long lastEventNs = 0;
                long lastWallTicks = Stopwatch.GetTimestamp();

                while (_running)
                {
                    nint n = _fnGetEvents(queue, buffer, (nuint)batchCount);
                    if (n > 0)
                    {
                        float sumX = 0f, sumY = 0f, sumZ = 0f;
                        int count = (int)Math.Min((long)n, batchCount);
                        for (int i = 0; i < count; i++)
                        {
                            IntPtr ev = IntPtr.Add(buffer, i * ASensorEventSizeBytes);
                            int evType = Marshal.ReadInt32(ev, 8);
                            if (evType != ASENSOR_TYPE_GYROSCOPE && evType != ASENSOR_TYPE_GYROSCOPE_UNCALIBRATED)
                                continue;

                            long tsNs = Marshal.ReadInt64(ev, 16);
                            float dtSec;
                            if (lastEventNs > 0 && tsNs > lastEventNs)
                                dtSec = (float)Math.Clamp((tsNs - lastEventNs) * 1e-9, 0.001, 0.05);
                            else
                            {
                                long nowT = Stopwatch.GetTimestamp();
                                dtSec = (float)Math.Clamp((nowT - lastWallTicks) / (double)Stopwatch.Frequency, 0.001, 0.03);
                                lastWallTicks = nowT;
                            }
                            lastEventNs = tsNs;

                            float gx = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(ev, 24));
                            float gy = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(ev, 28));
                            float gz = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(ev, 32));

                            if (float.IsFinite(gx) && float.IsFinite(gy) && float.IsFinite(gz))
                            {
                                sumX += gx * dtSec;
                                sumY += gy * dtSec;
                                sumZ += gz * dtSec;
                            }
                        }

                        if (sumX != 0f || sumY != 0f || sumZ != 0f)
                        {
                            lock (_lock)
                            {
                                _accX += sumX;
                                _accY += sumY;
                                _accZ += sumZ;
                            }
                        }
                    }

                    Thread.Sleep(6);
                }
            }
            catch (Exception ex)
            {
                _status = $"err ({ex.GetType().Name})";
                _running = false;
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                    Marshal.FreeHGlobal(buffer);
                try
                {
                    if (queue != IntPtr.Zero && sensor != IntPtr.Zero)
                        _fnDisableSensor?.Invoke(queue, sensor);
                    if (mgr != IntPtr.Zero && queue != IntPtr.Zero)
                        _fnDestroyQueue?.Invoke(mgr, queue);
                }
                catch
                {
                    // Ignore cleanup errors
                }
            }
        }
    }
}
