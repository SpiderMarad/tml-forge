using System;
using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace UniversalKbmBridge.Config
{
    public class CustomTouchButton
    {
        [DefaultValue("E")]
        public string Label = "E";

        [DefaultValue("E")]
        public string Binding = "E";

        [DefaultValue("")]
        public string Icon = "";

        [DefaultValue(false)]
        public bool IsToggle = false;

        [Range(0.04f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.795f)]
        public float X = 0.795f;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.720f)]
        public float Y = 0.720f;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float Scale = 1.0f;

        [Range(0, 7)]
        [DefaultValue(0)]
        public int ColorIndex = 0;

        public CustomTouchButton()
        {
        }

        public CustomTouchButton(string label, string binding, bool isToggle, float x, float y, float scale = 1.0f, int colorIndex = 0, string icon = "")
        {
            Label = label ?? "BTN";
            Binding = binding ?? "E";
            Icon = icon ?? "";
            IsToggle = isToggle;
            X = x;
            Y = y;
            Scale = scale;
            ColorIndex = colorIndex;
        }

        public override string ToString()
        {
            string mode = IsToggle ? "Toggle" : "Hold";
            string iconTag = !string.IsNullOrEmpty(Icon) && !Icon.Equals("None", StringComparison.OrdinalIgnoreCase) ? $" [{Icon}]" : "";
            return $"{Label}{iconTag} -> {Binding} ({Scale:0.00}x, {mode})";
        }

        public override bool Equals(object obj)
        {
            if (obj is not CustomTouchButton other)
                return false;

            return string.Equals(Label, other.Label, StringComparison.Ordinal)
                && string.Equals(Binding, other.Binding, StringComparison.Ordinal)
                && string.Equals(Icon ?? "", other.Icon ?? "", StringComparison.Ordinal)
                && IsToggle == other.IsToggle
                && MathF.Abs(X - other.X) < 0.0005f
                && MathF.Abs(Y - other.Y) < 0.0005f
                && MathF.Abs(Scale - other.Scale) < 0.0005f
                && ColorIndex == other.ColorIndex;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Label, Binding, Icon ?? "", IsToggle, X, Y, Scale, ColorIndex);
        }
    }

    public class RadialSlice
    {
        [DefaultValue("F5")]
        public string Label = "F5";

        [DefaultValue("F5")]
        public string Binding = "F5";

        [DefaultValue("Camera")]
        public string Icon = "Camera";

        [Range(0, 7)]
        [DefaultValue(0)]
        public int ColorIndex = 0;

        public RadialSlice()
        {
        }

        public RadialSlice(string label, string binding, string icon = "", int colorIndex = 0)
        {
            Label = label ?? "ACT";
            Binding = binding ?? "F5";
            Icon = icon ?? "";
            ColorIndex = colorIndex;
        }

        public override string ToString()
        {
            return $"{Label} -> {Binding}";
        }

        public override bool Equals(object obj)
        {
            if (obj is not RadialSlice other)
                return false;

            return string.Equals(Label, other.Label, StringComparison.Ordinal)
                && string.Equals(Binding, other.Binding, StringComparison.Ordinal)
                && string.Equals(Icon ?? "", other.Icon ?? "", StringComparison.Ordinal)
                && ColorIndex == other.ColorIndex;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Label, Binding, Icon ?? "", ColorIndex);
        }
    }
}
