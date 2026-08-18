using System;
using System.Collections.Generic;
using FanControl.Plugins;

namespace FanControl.ThinkPad
{
    public class ThinkPadPlugin : IPlugin2
    {
        private readonly IPluginLogger _logger;
        private readonly IPluginDialog _dialog;
        private ThinkPadEC _ec;
        private readonly List<IPluginSensor> _allSensors = new List<IPluginSensor>();
        private bool _isThinkPad = true;
        private bool _driverReady = false;

        public string Name => "ThinkPad Fan Control";

        public ThinkPadPlugin(IPluginLogger logger, IPluginDialog dialog)
        {
            _logger = logger;
            _dialog = dialog;
        }

        public ThinkPadPlugin()
        {
        }

        /// <summary>
        /// Phase 1: Early detection only. DO NOT init the driver here —
        /// FanControl's WinRing0 kernel driver is not loaded yet!
        /// </summary>
        public void Initialize()
        {
            try
            {
                _isThinkPad = ThinkPadEC.IsThinkPadHardware();
                if (!_isThinkPad)
                {
                    _logger?.Log("ThinkPadPlugin: Not a ThinkPad. Plugin inactive.");
                    return;
                }

                // Create EC object but DO NOT call InitDriver() yet
                _ec = new ThinkPadEC(_logger);
                _logger?.Log("ThinkPadPlugin: ThinkPad detected. Driver init deferred to Load().");
            }
            catch (Exception ex)
            {
                _logger?.Log($"ThinkPadPlugin: Initialize error: {ex.Message}");
            }
        }

        /// <summary>
        /// Phase 2: FanControl's backends (LHM, WinRing0) are now loaded.
        /// THIS is the right time to probe for kernel device handles.
        /// </summary>
        public void Load(IPluginSensorsContainer container)
        {
            if (!_isThinkPad || _ec == null) return;

            // NOW init the driver — WinRing0 kernel device should be available
            _ec.InitDriver();
            _driverReady = _ec.IsDriverAvailable;
            _logger?.Log($"ThinkPadPlugin: Driver = {_ec.DriverType}, ready = {_driverReady}");

            // Initial snapshot
            _ec.RefreshSnapshot();

            // Temperature sensors
            var tempOffsets = new (byte off, string id, string name)[]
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

            foreach (var (off, id, name) in tempOffsets)
            {
                var s = new ThinkPadTempSensor(_ec, id, name, off);
                container.TempSensors.Add(s);
                _allSensors.Add(s);
            }

            // Fan RPM sensors
            var fan1 = new ThinkPadFanRpmSensor(_ec, "ThinkPad/Fan/RPM", "ThinkPad Fan 1 RPM (CPU)", 0);
            var fan2 = new ThinkPadFanRpmSensor(_ec, "ThinkPad/Fan/RPM2", "ThinkPad Fan 2 RPM (GPU)", 1);
            container.FanSensors.Add(fan1);
            container.FanSensors.Add(fan2);
            _allSensors.Add(fan1);
            _allSensors.Add(fan2);

            // Fan control sensors
            var master = new ThinkPadControlSensor(_ec, "ThinkPad/Control/Fan", "ThinkPad Fan Control (Master)", 0);
            var ctrl1 = new ThinkPadControlSensor(_ec, "ThinkPad/Control/Fan1", "ThinkPad Fan 1 (CPU)", 1);
            var ctrl2 = new ThinkPadControlSensor(_ec, "ThinkPad/Control/Fan2", "ThinkPad Fan 2 (GPU)", 2);
            container.ControlSensors.Add(master);
            container.ControlSensors.Add(ctrl1);
            container.ControlSensors.Add(ctrl2);
            _allSensors.Add(master);
            _allSensors.Add(ctrl1);
            _allSensors.Add(ctrl2);

            _logger?.Log($"ThinkPadPlugin: Registered {_allSensors.Count} sensors.");
        }

        private int _updateCount = 0;

        public void Update()
        {
            if (!_isThinkPad || _ec == null) return;

            // Lazy retry: if driver wasn't ready at Load(), try again on first few updates
            if (!_driverReady && _updateCount < 5)
            {
                _ec.InitDriver();
                _driverReady = _ec.IsDriverAvailable;
                if (_driverReady)
                    _logger?.Log($"ThinkPadPlugin: Late driver connect succeeded: {_ec.DriverType}");
            }
            _updateCount++;

            _ec.RefreshSnapshot();

            foreach (var sensor in _allSensors)
                sensor.Update();
        }

        public void Close()
        {
            _ec?.Dispose();
            _ec = null;
            _allSensors.Clear();
        }
    }
}
