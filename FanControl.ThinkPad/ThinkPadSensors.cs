using FanControl.Plugins;

namespace FanControl.ThinkPad
{
    public class ThinkPadTempSensor : IPluginSensor
    {
        private readonly ThinkPadEC _ec;
        private readonly byte _offset;

        public string Id { get; }
        public string Name { get; }
        public float? Value { get; private set; } = 40f;

        public ThinkPadTempSensor(ThinkPadEC ec, string id, string name, byte offset)
        {
            _ec = ec;
            Id = id;
            Name = name;
            _offset = offset;
            Update();
        }

        public void Update()
        {
            byte rawTemp = _ec.Snapshot.Temps[_offset];
            if (rawTemp > 0 && rawTemp < 128)
            {
                Value = (float)rawTemp;
            }
            else if (!Value.HasValue)
            {
                Value = 0f;
            }
        }
    }

    public class ThinkPadFanRpmSensor : IPluginSensor
    {
        private readonly ThinkPadEC _ec;
        private readonly byte _fanIndex;

        public string Id { get; }
        public string Name { get; }
        public float? Value { get; private set; } = 0f;

        public ThinkPadFanRpmSensor(ThinkPadEC ec, string id, string name, byte fanIndex)
        {
            _ec = ec;
            Id = id;
            Name = name;
            _fanIndex = fanIndex;
            Update();
        }

        public void Update()
        {
            int rpm = (_fanIndex == 1) ? _ec.Snapshot.Fan2Rpm : _ec.Snapshot.Fan1Rpm;
            Value = (float)rpm;
        }
    }

    public class ThinkPadControlSensor : IPluginControlSensor
    {
        private readonly ThinkPadEC _ec;
        private readonly byte _fanIndex;
        private float? _targetPercent = null;

        public string Id { get; }
        public string Name { get; }
        public float? Value { get; private set; } = 0f;

        public ThinkPadControlSensor(ThinkPadEC ec, string id, string name, byte fanIndex = 0)
        {
            _ec = ec;
            Id = id;
            Name = name;
            _fanIndex = fanIndex;
            Value = 0f;
        }

        public void Update()
        {
            Value = _targetPercent.HasValue ? _targetPercent.Value : 0f;
        }

        public static byte PercentToEcLevel(float percent)
        {
            // Map 0-100% to hardware ThinkPad EC Fan Levels (0-7):
            //   0%         → Level 0 (0x00, Fan Off)
            //   1% - 15%   → Level 1 (0x01, ~1800 RPM)
            //   16% - 28%  → Level 2 (0x02, ~2400 RPM)
            //   29% - 42%  → Level 3 (0x03, ~2900 RPM)
            //   43% - 57%  → Level 4 (0x04, ~3300 RPM)
            //   58% - 71%  → Level 5 (0x05, ~3700 RPM)
            //   72% - 85%  → Level 6 (0x06, ~4100 RPM)
            //   86% - 100% → Level 7 (0x07, ~4460 RPM - Hardware Maximum)
            if (percent <= 0.5f) return 0;
            if (percent <= 15f) return 1;
            if (percent <= 28f) return 2;
            if (percent <= 42f) return 3;
            if (percent <= 57f) return 4;
            if (percent <= 71f) return 5;
            if (percent <= 85f) return 6;
            return 7; // Level 7 is 4460 RPM Max
        }

        public void Set(float val)
        {
            if (val < 0f) val = 0f;
            if (val > 100f) val = 100f;
            _targetPercent = val;

            byte ecLevel = PercentToEcLevel(val);
            _ec.SetFanControl(ecLevel, _fanIndex);
            Value = _targetPercent.Value;
        }

        public void Reset()
        {
            _targetPercent = null;
            _ec.SetFanControl(0x80, _fanIndex); // Restore BIOS automatic control
            Value = 0f;
        }
    }
}
