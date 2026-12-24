using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using FanControl.Plugins;

namespace FanControl.ThinkPad
{
    public static class ThinkPadLogger
    {
        private static readonly object _lock = new object();
        private static string _logPath;

        static ThinkPadLogger()
        {
            try
            {
                _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "thinkpad_plugin.log");
            }
            catch
            {
                _logPath = "thinkpad_plugin.log";
            }
        }

        public static void Log(string message, IPluginLogger pluginLogger = null)
        {
            pluginLogger?.Log(message);
            try
            {
                lock (_lock)
                {
                    File.AppendAllText(_logPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
                }
            }
            catch { }
        }
    }

    public enum PortDriverType
    {
        None,
        PawnIoAcpiEc,
        PawnIoLpcIo,
        DirectKernelDevice,
        ReflectedDriver,
        Mock
    }

    public class ThinkPadSnapshot
    {
        public int Fan1Rpm { get; set; }
        public int Fan2Rpm { get; set; }
        public byte[] Temps { get; set; } = new byte[256];
        public bool IsValid { get; set; }
    }

    /// <summary>
    /// ThinkPad Embedded Controller access via LibreHardwareMonitor / PawnIO and raw port I/O.
    /// </summary>
    public class ThinkPadEC : IDisposable
    {
        public const string VERSION = "3.2.0";

        // EC port pairs
        public const ushort EC_TYPE1_CTRL = 0x1604;
        public const ushort EC_TYPE1_DATA = 0x1600;
        public const ushort EC_TYPE2_CTRL = 0x66;
        public const ushort EC_TYPE2_DATA = 0x62;

        // EC status flags
        private const byte EC_FLAG_OBF = 0x01;
        private const byte EC_FLAG_IBF = 0x02;
        private const byte EC_FLAG_CMD = 0x08;

        // EC commands
        private const byte EC_CMD_READ  = 0x80;
        private const byte EC_CMD_WRITE = 0x81;

        // EC register offsets
        public const byte EC_FAN_CTRL     = 0x2F;
        public const byte EC_FAN_SWITCH   = 0x31;
        public const byte EC_FAN_RPM_LO   = 0x84;
        public const byte EC_FAN_RPM_HI   = 0x85;
        public const byte EC_TEMP_BASE    = 0x78;
        public const byte EC_TEMP_EXT     = 0xC0;

        public const byte FAN_SELECT_CPU  = 0x00;
        public const byte FAN_SELECT_GPU  = 0x01;
        public const byte FAN_AUTO        = 0x80;

        /// <summary>Maximum time to wait for an EC status flag before a transaction is abandoned.</summary>
        private const int EC_TIMEOUT_MS = 100;

        /// <summary>
        /// How long a read waits for OBF before taking the latched data byte (see <see cref="WaitReadData"/>).
        /// The EC answered within 5 ms on every wait measured on a ThinkPad with the shared ACPI EC.
        /// </summary>
        private const int EC_OBF_TIMEOUT_MS = 2;

        /// <summary>Attempts per EC read; an attempt fails when another EC client interrupts it.</summary>
        private const int EC_READ_ATTEMPTS = 3;

        /// <summary>Marks a fan level as unknown so the next <see cref="SetFanControl"/> call writes it.</summary>
        private const byte LEVEL_UNKNOWN = 0xFF;

        /// <summary>
        /// Fan 2 RPM is refreshed only every Nth poll because reading it needs two selector writes (0x31).
        /// Single-fan models still do these writes; detecting them would avoid that.
        /// </summary>
        private const int FAN2_POLL_INTERVAL = 5;

        /// <summary>EC temperature registers: polled by RefreshSnapshot() and registered as sensors by ThinkPadPlugin.Load().</summary>
        public static readonly (byte Offset, string Id, string Name)[] TEMP_SENSORS =
        {
            (0x78, "ThinkPad/Temp/CPU", "ThinkPad CPU Temp"),
            (0x79, "ThinkPad/Temp/APS", "ThinkPad APS Temp"),
            (0x7A, "ThinkPad/Temp/CRD", "ThinkPad CRD Temp"),
            (0x7B, "ThinkPad/Temp/GPU", "ThinkPad GPU Temp"),
            (0x7C, "ThinkPad/Temp/BAT", "ThinkPad Battery Temp"),
            (0xC0, "ThinkPad/Temp/BUS", "ThinkPad BUS Temp"),
            (0xC1, "ThinkPad/Temp/PCI", "ThinkPad PCI Temp"),
            (0xC2, "ThinkPad/Temp/PWR", "ThinkPad Power Temp"),
        };

        /// <summary>Last level successfully written per physical fan (index 0 = CPU, 1 = GPU).</summary>
        private readonly byte[] _fanLevel = { LEVEL_UNKNOWN, LEVEL_UNKNOWN };

        /// <summary>
        /// Last value read from 0x2F, by the poll or after a level write. Only used by
        /// <see cref="SetFanControl"/> to notice that the firmware replaced our levels.
        /// </summary>
        private byte _lastFanCtrl = FAN_AUTO;

        /// <summary>Number of snapshot refreshes, used to schedule the fan 2 RPM read.</summary>
        private int _pollCount;

        // Active port pair (detected at init)
        private ushort _ctrlPort = EC_TYPE1_CTRL;
        private ushort _dataPort = EC_TYPE1_DATA;

        // Active Port I/O delegates
        private Func<ushort, byte> _readPortFunc;
        private Action<ushort, byte> _writePortFunc;
        private IDisposable _pawnIoDisposable;

        private Mutex _ecMutex;
        private readonly IPluginLogger _logger;
        private PortDriverType _driverType = PortDriverType.None;
        private string _driverDetails = "";

        public ThinkPadSnapshot Snapshot { get; } = new ThinkPadSnapshot();
        public bool IsDriverAvailable => _driverType != PortDriverType.None && _driverType != PortDriverType.Mock;
        public bool IsMockMode => _driverType == PortDriverType.Mock || _driverType == PortDriverType.None;
        public PortDriverType DriverType => _driverType;
        public string DriverDetails => _driverDetails;

        public ThinkPadEC(IPluginLogger logger = null)
        {
            _logger = logger;
            try { _ecMutex = new Mutex(false, "Global\\Access_Thinkpad_EC"); }
            catch { _ecMutex = new Mutex(false, "Access_Thinkpad_EC"); }
        }

        public static bool IsThinkPadHardware()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"HARDWARE\DESCRIPTION\System\BIOS"))
                {
                    if (key == null) return false;
                    string vendor = key.GetValue("SystemManufacturer") as string ?? "";
                    string family = key.GetValue("SystemFamily") as string ?? "";
                    string product = key.GetValue("SystemProductName") as string ?? "";

                    bool lenovo = vendor.IndexOf("LENOVO", StringComparison.OrdinalIgnoreCase) >= 0
                               || vendor.IndexOf("IBM", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!lenovo) return false;

                    return family.IndexOf("ThinkPad", StringComparison.OrdinalIgnoreCase) >= 0
                        || product.IndexOf("ThinkPad", StringComparison.OrdinalIgnoreCase) >= 0
                        || lenovo;
                }
            }
            catch { return false; }
        }

        // ================================================================
        //  DRIVER INITIALIZATION — Called during Load() phase
        // ================================================================

        public void InitDriver()
        {
            ThinkPadLogger.Log($"=== ThinkPad EC v{VERSION} — InitDriver() ===", _logger);
            ThinkPadLogger.Log($"Admin: {CheckIsAdmin()}, 64-bit: {Environment.Is64BitProcess}", _logger);

            // Strategy 1: PawnIO directly with LpcACPIEC.bin (Raw port I/O with 16-bit addressing)
            if (TryInitPawnIoAcpiEc())
            {
                DetectPortPair();
                if (ValidateEcAccess())
                {
                    ThinkPadLogger.Log($"[SUCCESS] Connected via PawnIO ACPI EC ({_driverDetails})", _logger);
                    return;
                }
            }

            // Strategy 2: LibreHardwareMonitor LpcIo
            if (TryInitPawnIoLpcIo())
            {
                DetectPortPair();
                if (ValidateEcAccess())
                {
                    ThinkPadLogger.Log($"[SUCCESS] Connected via PawnIO LpcIo ({_driverDetails})", _logger);
                    return;
                }
            }

            // Strategy 3: Generic Assembly Reflection
            if (TryReflectGeneralDriver())
            {
                DetectPortPair();
                if (ValidateEcAccess())
                {
                    ThinkPadLogger.Log($"[SUCCESS] Connected via Reflected Driver ({_driverDetails})", _logger);
                    return;
                }
            }

            // Fallback: Mock mode
            _driverType = PortDriverType.Mock;
            ThinkPadLogger.Log("*** ALL HARDWARE DRIVER STRATEGIES FAILED — Running in Mock Mode ***", _logger);
        }

        // ----------------------------------------------------------------
        //  Strategy 1: Direct PawnIO + LpcACPIEC.bin
        // ----------------------------------------------------------------

        private bool TryInitPawnIoAcpiEc()
        {
            try
            {
                var assemblies = GetAvailableAssemblies();
                foreach (var asm in assemblies)
                {
                    var pawnIoType = asm.GetType("LibreHardwareMonitor.PawnIo.PawnIo");
                    if (pawnIoType == null) continue;

                    var loadM = pawnIoType.GetMethod("LoadModuleFromResource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (loadM == null) continue;

                    object pawnIo = null;
                    string[] binNames = {
                        "LibreHardwareMonitor.Resources.PawnIo.LpcACPIEC.bin",
                        "LibreHardwareMonitor.Resources.PawnIo.LpcIO.bin",
                        "LibreHardwareMonitor.Resources.PawnIo.LpcCrOSEC.bin"
                    };

                    foreach (var binName in binNames)
                    {
                        try
                        {
                            pawnIo = loadM.Invoke(null, new object[] { asm, binName });
                            if (pawnIo != null)
                            {
                                var isLoadedProp = pawnIoType.GetProperty("IsLoaded", BindingFlags.Public | BindingFlags.Instance);
                                bool isLoaded = (bool)(isLoadedProp?.GetValue(pawnIo) ?? false);
                                ThinkPadLogger.Log($"[PAWNIO] Loaded {binName}: IsLoaded={isLoaded}", _logger);
                                if (isLoaded) break;
                            }
                        }
                        catch (Exception ex)
                        {
                            ThinkPadLogger.Log($"[PAWNIO] Failed {binName}: {ex.InnerException?.Message ?? ex.Message}", _logger);
                        }
                    }

                    if (pawnIo == null) continue;

                    var executeM = pawnIoType.GetMethod("Execute", new[] { typeof(string), typeof(long[]), typeof(int) });
                    if (executeM == null) continue;

                    // Bind delegates to PawnIO Execute
                    _readPortFunc = (ushort port) =>
                    {
                        try
                        {
                            long[] args = new long[] { (long)port };
                            var res = (long[])executeM.Invoke(pawnIo, new object[] { "ioctl_pio_read", args, 1 });
                            if (res != null && res.Length > 0) return (byte)res[0];

                            // Try fallback function names
                            res = (long[])executeM.Invoke(pawnIo, new object[] { "ioctl_pio_inb", args, 1 });
                            if (res != null && res.Length > 0) return (byte)res[0];
                            return 0xFF;
                        }
                        catch { return 0xFF; }
                    };

                    _writePortFunc = (ushort port, byte val) =>
                    {
                        try
                        {
                            long[] args = new long[] { (long)port, (long)val };
                            executeM.Invoke(pawnIo, new object[] { "ioctl_pio_write", args, 0 });
                        }
                        catch
                        {
                            try
                            {
                                long[] args = new long[] { (long)port, (long)val };
                                executeM.Invoke(pawnIo, new object[] { "ioctl_pio_outb", args, 0 });
                            }
                            catch { }
                        }
                    };

                    _pawnIoDisposable = pawnIo as IDisposable;
                    _driverType = PortDriverType.PawnIoAcpiEc;
                    _driverDetails = $"PawnIO + LpcACPIEC in {asm.GetName().Name}";
                    return true;
                }
            }
            catch (Exception ex)
            {
                ThinkPadLogger.Log($"[PAWNIO] TryInitPawnIoAcpiEc error: {ex.Message}", _logger);
            }
            return false;
        }

        // ----------------------------------------------------------------
        //  Strategy 2: LibreHardwareMonitor PawnIO (LpcIo)
        // ----------------------------------------------------------------

        private bool TryInitPawnIoLpcIo()
        {
            try
            {
                var assemblies = GetAvailableAssemblies();
                foreach (var asm in assemblies)
                {
                    var lpcIoType = asm.GetType("LibreHardwareMonitor.PawnIo.LpcIo");
                    if (lpcIoType == null) continue;

                    object instance = null;
                    try { instance = Activator.CreateInstance(lpcIoType); } catch { }
                    if (instance == null) continue;

                    var readM = lpcIoType.GetMethod("ReadPort", new[] { typeof(ushort) });
                    var writeM = lpcIoType.GetMethod("WritePort", new[] { typeof(ushort), typeof(byte) });

                    if (readM == null || writeM == null) continue;

                    _readPortFunc = (ushort port) =>
                    {
                        try { return (byte)readM.Invoke(instance, new object[] { port }); }
                        catch { return 0xFF; }
                    };

                    _writePortFunc = (ushort port, byte val) =>
                    {
                        try { writeM.Invoke(instance, new object[] { port, val }); }
                        catch { }
                    };

                    _pawnIoDisposable = instance as IDisposable;
                    _driverType = PortDriverType.PawnIoLpcIo;
                    _driverDetails = $"LibreHardwareMonitor.PawnIo.LpcIo in {asm.GetName().Name}";
                    return true;
                }
            }
            catch (Exception ex)
            {
                ThinkPadLogger.Log($"[PAWNIO] LpcIo init error: {ex.Message}", _logger);
            }
            return false;
        }

        // ----------------------------------------------------------------
        //  Strategy 3: Generic Assembly Reflection
        // ----------------------------------------------------------------

        private bool TryReflectGeneralDriver()
        {
            var assemblies = GetAvailableAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types = null;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                catch { continue; }
                if (types == null) continue;

                foreach (var t in types)
                {
                    if (t == null) continue;
                    string tName = t.Name;

                    if (t.Assembly.GetName().Name.Contains("NDD")) continue;

                    try
                    {
                        MethodInfo readM = null, writeM = null;
                        foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                            | BindingFlags.Static | BindingFlags.Instance))
                        {
                            if (IsPortReadMethod(m))  readM = m;
                            if (IsPortWriteMethod(m)) writeM = m;
                        }

                        if (readM == null || writeM == null) continue;

                        var rPType = readM.GetParameters()[0].ParameterType;
                        var wPType = writeM.GetParameters()[0].ParameterType;
                        if (!IsPrimitivePortType(rPType) || !IsPrimitivePortType(wPType)) continue;

                        object instance = null;
                        if (!readM.IsStatic || !writeM.IsStatic)
                        {
                            instance = CreateOrFindInstance(t);
                            if (instance == null) continue;
                        }

                        var rPt = rPType;
                        var wPt1 = wPType;
                        var wPt2 = writeM.GetParameters()[1].ParameterType;
                        object rInst = readM.IsStatic ? null : instance;
                        object wInst = writeM.IsStatic ? null : instance;

                        _readPortFunc = (ushort port) =>
                        {
                            try
                            {
                                object res = readM.Invoke(rInst, new[] { Convert.ChangeType(port, rPt) });
                                return Convert.ToByte(res);
                            }
                            catch { return 0xFF; }
                        };

                        _writePortFunc = (ushort port, byte val) =>
                        {
                            try
                            {
                                writeM.Invoke(wInst, new[] {
                                    Convert.ChangeType(port, wPt1),
                                    Convert.ChangeType(val, wPt2)
                                });
                            }
                            catch { }
                        };

                        _driverType = PortDriverType.ReflectedDriver;
                        _driverDetails = $"{t.FullName} in {asm.GetName().Name}";
                        return true;
                    }
                    catch { }
                }
            }
            return false;
        }

        private static bool IsPrimitivePortType(Type t)
        {
            return t == typeof(ushort) || t == typeof(uint) || t == typeof(int)
                || t == typeof(short) || t == typeof(ulong) || t == typeof(long);
        }

        private static bool IsPortReadMethod(MethodInfo m)
        {
            if (m.GetParameters().Length != 1) return false;
            string n = m.Name;
            return n.Equals("ReadPort", StringComparison.OrdinalIgnoreCase)
                || n.Equals("ReadIoPort", StringComparison.OrdinalIgnoreCase)
                || n.Equals("ReadIoPortByte", StringComparison.OrdinalIgnoreCase)
                || n.Equals("DlPortReadPortUchar", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPortWriteMethod(MethodInfo m)
        {
            if (m.GetParameters().Length != 2) return false;
            string n = m.Name;
            return n.Equals("WritePort", StringComparison.OrdinalIgnoreCase)
                || n.Equals("WriteIoPort", StringComparison.OrdinalIgnoreCase)
                || n.Equals("WriteIoPortByte", StringComparison.OrdinalIgnoreCase)
                || n.Equals("DlPortWritePortUchar", StringComparison.OrdinalIgnoreCase);
        }

        private static object CreateOrFindInstance(Type t)
        {
            try { return Activator.CreateInstance(t); } catch { }

            foreach (var name in new[] { "Instance", "Default", "Current" })
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (prop != null) try { return prop.GetValue(null); } catch { }

                var field = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (field != null) try { return field.GetValue(null); } catch { }
            }
            return null;
        }

        private List<Assembly> GetAvailableAssemblies()
        {
            var list = new List<Assembly>(AppDomain.CurrentDomain.GetAssemblies());
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var dll in Directory.GetFiles(baseDir, "*.dll", SearchOption.TopDirectoryOnly))
            {
                try
                {
#if NETCOREAPP || NET8_0_OR_GREATER
                    var a = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
#else
                    var a = Assembly.LoadFrom(dll);
#endif
                    if (a != null && !list.Contains(a)) list.Add(a);
                }
                catch { }
            }
            return list;
        }

        // ================================================================
        //  PORT I/O & EC PROTOCOL
        // ================================================================

        private byte ReadPort(ushort port)
        {
            if (_readPortFunc != null) return _readPortFunc(port);
            return 0xFF;
        }

        private void WritePort(ushort port, byte value)
        {
            _writePortFunc?.Invoke(port, value);
        }

        private void DetectPortPair()
        {
            // Try Type 1 first (0x1604/0x1600) — ThinkPad P15, T, X, W series
            _ctrlPort = EC_TYPE1_CTRL;
            _dataPort = EC_TYPE1_DATA;
            if (ValidateEcAccess())
            {
                ThinkPadLogger.Log($"[PORTS] Using Type 1 (0x1604/0x1600)", _logger);
                return;
            }

            // Try Type 2 (0x66/0x62) — older models
            _ctrlPort = EC_TYPE2_CTRL;
            _dataPort = EC_TYPE2_DATA;
            if (ValidateEcAccess())
            {
                ThinkPadLogger.Log($"[PORTS] Using Type 2 (0x66/0x62)", _logger);
                return;
            }

            // Default to Type 1
            _ctrlPort = EC_TYPE1_CTRL;
            _dataPort = EC_TYPE1_DATA;
            ThinkPadLogger.Log("[PORTS] Defaulting to Type 1 (0x1604/0x1600)", _logger);
        }

        private bool ValidateEcAccess()
        {
            if (EcReadByte(EC_TEMP_BASE, out byte temp) && temp > 0 && temp < 128)
            {
                ThinkPadLogger.Log($"[VALIDATE] EC access OK — CPU temp = {temp}°C", _logger);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Waits until all <paramref name="flags"/> are clear in the EC status register. The EC normally
        /// answers within microseconds, so this spins (SpinWait backs off to yielding by itself) and
        /// gives up after EC_TIMEOUT_MS.
        /// </summary>
        private bool WaitEcClear(byte flags)
        {
            return SpinWait.SpinUntil(() => (ReadPort(_ctrlPort) & flags) == 0, EC_TIMEOUT_MS);
        }

        public bool EcReadByte(byte offset, out byte value)
        {
            value = 0;
            if (_readPortFunc == null) return false;

            for (int attempt = 0; attempt < EC_READ_ATTEMPTS; attempt++)
            {
                if (TryEcReadByte(offset, out value)) return true;
            }
            return false;
        }

        /// <summary>One ACPI EC read transaction (RD_EC); fails if another EC client interrupted it.</summary>
        private bool TryEcReadByte(byte offset, out byte value)
        {
            value = 0;
            if (!WaitEcClear(EC_FLAG_IBF | EC_FLAG_OBF)) return false;
            WritePort(_ctrlPort, EC_CMD_READ);
            if (!WaitEcClear(EC_FLAG_IBF)) return false;
            WritePort(_dataPort, offset);
            if (!WaitReadData()) return false;
            value = ReadPort(_dataPort);
            return true;
        }

        /// <summary>
        /// Waits, after the address byte of a read was written, until the requested byte can be taken
        /// from the data port. Per ACPI spec that is when the EC sets OBF. On the shared ACPI EC
        /// (0x62/0x66) another client, presumably Windows' EC driver whose GPE fires on OBF, can drain
        /// OBF before it is seen here; the byte then stays latched in the data port. The latch is only
        /// trusted if no other client wrote a command (CMD set) at any point after our address byte,
        /// so this spins without sleeping to not miss one.
        /// </summary>
        private bool WaitReadData()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long idleSinceMs = -1;
            while (true)
            {
                byte status = ReadPort(_ctrlPort);
                if ((status & EC_FLAG_OBF) != 0) return true;
                if ((status & EC_FLAG_CMD) != 0) return false;

                long now = sw.ElapsedMilliseconds;
                if ((status & EC_FLAG_IBF) != 0)
                {
                    if (now >= EC_TIMEOUT_MS) return false; // EC still busy with our address byte
                }
                else if (idleSinceMs < 0)
                {
                    idleSinceMs = now;
                }
                else if (now - idleSinceMs >= EC_OBF_TIMEOUT_MS)
                {
                    return true;
                }
                Thread.Sleep(0);
            }
        }

        public bool EcWriteByte(byte offset, byte data)
        {
            if (_writePortFunc == null) return false;

            if (!WaitEcClear(EC_FLAG_IBF | EC_FLAG_OBF)) return false;
            WritePort(_ctrlPort, EC_CMD_WRITE);
            if (!WaitEcClear(EC_FLAG_IBF)) return false;
            WritePort(_dataPort, offset);
            if (!WaitEcClear(EC_FLAG_IBF)) return false;
            WritePort(_dataPort, data);
            if (!WaitEcClear(EC_FLAG_IBF)) return false;
            return true;
        }

        // ================================================================
        //  HIGH-LEVEL: Refresh Snapshot & Control
        // ================================================================

        /// <summary>
        /// Acquires _ecMutex. An abandoned mutex (its owner died) is acquired as well and must be
        /// released like any other; treating it as a failure would leave this thread owning it forever.
        /// </summary>
        private bool LockEc(int timeoutMs)
        {
            try { return _ecMutex.WaitOne(timeoutMs); }
            catch (AbandonedMutexException) { return true; }
        }

        public bool RefreshSnapshot()
        {
            if (IsMockMode)
            {
                Snapshot.IsValid = true;
                return true;
            }

            bool locked = false;
            try
            {
                locked = LockEc(200);
                if (!locked || IsMockMode) return false; // IsMockMode: Dispose() ran while we waited

                // Monitoring is read-only in steady state. Any failed transaction aborts the poll
                // instead of continuing to hammer a busy EC.
                if (!EcReadByte(EC_FAN_CTRL, out byte fc)) return false;
                _lastFanCtrl = fc;

                if (!SelectFan(FAN_SELECT_CPU) || !ReadFanRpm(out int rpm1)) return false;
                Snapshot.Fan1Rpm = rpm1;

                foreach (var sensor in TEMP_SENSORS)
                {
                    if (!EcReadByte(sensor.Offset, out byte t)) return false;
                    Snapshot.Temps[sensor.Offset] = t;
                }

                if (_pollCount++ % FAN2_POLL_INTERVAL == 0 && SelectFan(FAN_SELECT_GPU))
                {
                    if (ReadFanRpm(out int rpm2)) Snapshot.Fan2Rpm = rpm2;
                    SelectFan(FAN_SELECT_CPU);
                }

                Snapshot.IsValid = true;
                return true;
            }
            catch { return false; }
            finally { if (locked) _ecMutex.ReleaseMutex(); }
        }

        /// <summary>Reads the RPM of the currently selected fan from 0x84/0x85.</summary>
        private bool ReadFanRpm(out int rpm)
        {
            rpm = 0;
            if (!EcReadByte(EC_FAN_RPM_LO, out byte lo) || !EcReadByte(EC_FAN_RPM_HI, out byte hi)) return false;

            int value = (hi << 8) | lo;
            if (value == 0 || value > 0x1FFF)
            {
                int reversed = (lo << 8) | hi;
                if (reversed > 0 && reversed <= 0x1FFF) value = reversed;
            }
            rpm = (value > 0 && value <= 0x1FFF) ? value : 0;
            return true;
        }

        /// <summary>
        /// Selects a fan by writing exactly 0x00 or 0x01 to 0x31; writes only when 0x31 holds another value.
        /// Other bits must not be kept: a ThinkPad was observed with 0x31 = 0x5A, which selects no fan
        /// and leaves 0xFFFF in the RPM registers.
        /// </summary>
        private bool SelectFan(byte fan)
        {
            if (!EcReadByte(EC_FAN_SWITCH, out byte current)) return false;
            if (current == fan) return true;
            if (!EcWriteByte(EC_FAN_SWITCH, fan)) return false;
            Thread.Sleep(5);
            return true;
        }

        /// <summary>
        /// Selects <paramref name="fan"/> and writes <paramref name="level"/> to 0x2F. The selector is
        /// written unconditionally: a wrong read of 0x31 must never send a level to the other fan.
        /// The EC applies 0x2F to the fan selected when it processes the write, not when it receives it,
        /// so 0x31 is left untouched for 50 ms afterwards; switching back right away sent fan 2's levels
        /// to fan 1 on a ThinkPad P16v Gen 1.
        /// </summary>
        private bool WriteFanLevel(byte fan, byte level)
        {
            if (!EcWriteByte(EC_FAN_SWITCH, fan)) return false;
            Thread.Sleep(50);
            bool written = EcWriteByte(EC_FAN_CTRL, level);
            Thread.Sleep(50);
            return written;
        }

        /// <summary>
        /// Writes the fan level synchronously. FanControl calls Set() on every tick, so the EC is
        /// only written when the level differs from the last successful write, or when the polled 0x2F
        /// holds none of the levels written, so a firmware reset (e.g. after resume) is re-applied.
        /// </summary>
        public void SetFanControl(byte fanLevel, byte fanIndex = 0)
        {
            if (IsMockMode) return;

            bool cpu = fanIndex != 2; // master (0) or fan 1
            bool gpu = fanIndex != 1; // master (0) or fan 2

            bool locked = false;
            try
            {
                locked = LockEc(1000);
                if (!locked || IsMockMode) return;

                // 0x2F reads back the last level written to either fan, so it only tells whether the
                // firmware replaced our levels (e.g. 0x80 after resume), not which fan holds which level.
                // Known hole: a reset goes unnoticed while one fan was itself set to the value the
                // firmware resets to. E.g. fan 2 handed back with 0x80 and fan 1 on a manual level:
                // after a firmware reset 0x2F reads 0x80, which matches fan 2, so fan 1's level is
                // not re-applied until it changes.
                bool ecHoldsOurLevel = _lastFanCtrl == _fanLevel[0] || _lastFanCtrl == _fanLevel[1];
                bool cpuDone = !cpu || (_fanLevel[0] == fanLevel && ecHoldsOurLevel);
                bool gpuDone = !gpu || (_fanLevel[1] == fanLevel && ecHoldsOurLevel);
                if (cpuDone && gpuDone) return;

                // SetFan lines go to thinkpad_plugin.log only, never to FanControl's logger: that one
                // does a synchronous Dispatcher.Invoke per line, and this runs on FanControl's timer
                // thread under its clock lock, which deadlocks when the UI thread wants that lock
                // (e.g. while closing).
                ThinkPadLogger.Log($"SetFan: level=0x{fanLevel:X2} fan={fanIndex} driver={_driverType} port=0x{_ctrlPort:X4}");

                ApplyLevel(fanLevel, cpu, gpu);

                if (EcReadByte(EC_FAN_CTRL, out byte rb))
                {
                    _lastFanCtrl = rb;
                    ThinkPadLogger.Log($"SetFan: verify 0x2F = 0x{rb:X2}");
                }
            }
            catch (Exception ex)
            {
                ThinkPadLogger.Log($"SetFan error: {ex.Message}");
            }
            finally { if (locked) _ecMutex.ReleaseMutex(); }
        }

        /// <summary>
        /// Writes <paramref name="level"/> to the chosen fans; the caller holds _ecMutex.
        /// A failed write leaves the level unknown so the next SetFanControl() retries it.
        /// </summary>
        private void ApplyLevel(byte level, bool cpu, bool gpu)
        {
            if (cpu) _fanLevel[0] = WriteFanLevel(FAN_SELECT_CPU, level) ? level : LEVEL_UNKNOWN;
            if (gpu) _fanLevel[1] = WriteFanLevel(FAN_SELECT_GPU, level) ? level : LEVEL_UNKNOWN;
        }

        private static bool CheckIsAdmin()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        public void Dispose()
        {
            bool locked = false;
            try
            {
                // Holding the mutex waits out any in-flight poll/write on another thread.
                locked = LockEc(1000);

                // Hand both fans back to the BIOS before the driver handle goes away. Done even
                // without the mutex: a collision with its holder can garble one transaction, but
                // skipping the restore could leave a fan switched off with nothing controlling it.
                if (IsDriverAvailable) ApplyLevel(FAN_AUTO, cpu: true, gpu: true);

                _driverType = PortDriverType.None; // later calls see IsMockMode and skip the EC
                _pawnIoDisposable?.Dispose();
                _pawnIoDisposable = null;
            }
            catch { }
            finally { if (locked) _ecMutex.ReleaseMutex(); }

            // _ecMutex is deliberately not disposed: a sensor or control call racing Close() may
            // still be waiting on it, and ReleaseMutex() on a disposed handle is what crashed in #1.
            // The finalizer closes the handle.
        }
    }
}
