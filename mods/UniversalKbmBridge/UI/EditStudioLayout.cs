using System;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class EditStudioLayout
    {
        // Shared normalized layout geometry so drawing and touch hit-testing match 1:1 on every screen size.
        public const int ToolbarCols = 7;
        public const int ToolbarRows = 2;
        public const int ToolbarSlotCount = 14;
        public static readonly string[] ToolbarActionIds = new[]
        {
            "ADD", "SZ-", "SZ+", "KEY", "NAME", "ICON", "LBL",
            "MODE", "CLR", "SHP", "OP-", "OP+", "DEL", "DONE"
        };

        public const int HeaderPillCount = 6;
        public static readonly string[] HeaderPillIds = new[]
        {
            "STYLE", "SLOT", "SNAP", "COPY", "PASTE", "RST"
        };

        public const int KeyPickerCols = 10;
        public const int KeyPickerRows = 6;

        public const int IconPickerCols = 6;
        public const int IconPickerRows = 5;

        public static NormRect GetToolbarPanelRect()
        {
            return new NormRect(0.10f, 0.112f, 0.80f, 0.212f);
        }

        public static NormRect GetHeaderPillRect(int index)
        {
            const float startX = 0.486f;
            const float totalW = 0.400f;
            const float gap = 0.006f;
            float w = (totalW - gap * (HeaderPillCount - 1)) / HeaderPillCount;
            return new NormRect(startX + index * (w + gap), 0.123f, w, 0.045f);
        }

        public static NormRect GetToolbarButtonRect(int slotIndex)
        {
            int row = slotIndex / ToolbarCols;
            int col = slotIndex % ToolbarCols;
            const float startX = 0.114f;
            const float totalW = 0.772f;
            const float gapX = 0.007f;
            float btnW = (totalW - gapX * (ToolbarCols - 1)) / ToolbarCols;
            float x = startX + col * (btnW + gapX);
            float y = row == 0 ? 0.181f : 0.250f;
            return new NormRect(x, y, btnW, 0.058f);
        }

        public static NormRect GetKeyPickerPanelRect()
        {
            return new NormRect(0.08f, 0.334f, 0.84f, 0.580f);
        }

        public static NormRect GetKeyPickerCloseRect()
        {
            return new NormRect(0.825f, 0.346f, 0.080f, 0.048f);
        }

        public static NormRect GetKeyPickerCellRect(int index)
        {
            int row = index / KeyPickerCols;
            int col = index % KeyPickerCols;
            const float startX = 0.095f;
            const float startY = 0.406f;
            const float totalW = 0.810f;
            const float totalH = 0.492f;
            const float gapX = 0.007f;
            const float gapY = 0.010f;
            float cellW = (totalW - gapX * (KeyPickerCols - 1)) / KeyPickerCols;
            float cellH = (totalH - gapY * (KeyPickerRows - 1)) / KeyPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        public static NormRect GetIconPickerPanelRect()
        {
            return new NormRect(0.11f, 0.334f, 0.78f, 0.585f);
        }

        public static NormRect GetIconPickerCloseRect()
        {
            return new NormRect(0.795f, 0.346f, 0.080f, 0.048f);
        }

        public static NormRect GetIconPickerCellRect(int index)
        {
            int row = index / IconPickerCols;
            int col = index % IconPickerCols;
            const float startX = 0.128f;
            const float startY = 0.406f;
            const float totalW = 0.744f;
            const float totalH = 0.498f;
            const float gapX = 0.010f;
            const float gapY = 0.012f;
            float cellW = (totalW - gapX * (IconPickerCols - 1)) / IconPickerCols;
            float cellH = (totalH - gapY * (IconPickerRows - 1)) / IconPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        // Compact top-only Android Rename bar
        public static NormRect GetRenamePanelRect()
        {
            return new NormRect(0.14f, 0.050f, 0.72f, 0.235f);
        }

        public static NormRect GetRenamePreviewRect()
        {
            return new NormRect(0.160f, 0.105f, 0.680f, 0.088f);
        }

        public static NormRect GetRenameCancelRect()
        {
            return new NormRect(0.160f, 0.205f, 0.145f, 0.066f);
        }

        public static NormRect GetRenameClearRect()
        {
            return new NormRect(0.315f, 0.205f, 0.135f, 0.066f);
        }

        public static NormRect GetRenameIconRect()
        {
            return new NormRect(0.460f, 0.205f, 0.165f, 0.066f);
        }

        public static NormRect GetRenameOkRect()
        {
            return new NormRect(0.635f, 0.205f, 0.205f, 0.066f);
        }

        // Live Sensitivity & Style Mini-Panel (toggled from Quick Dock -> SENS)
        public static NormRect GetSensPanelRect(float dockX, float dockY)
        {
            const float w = 0.36f;
            const float h = 0.415f;
            float x = Math.Clamp(dockX - w * 0.5f, 0.06f, 0.94f - w);
            float y = dockY > 0.52f ? Math.Max(0.04f, dockY - h - 0.095f) : Math.Min(0.54f, dockY + 0.115f);
            return new NormRect(x, y, w, h);
        }

        public static NormRect GetSensStyleRect(NormRect panel)
        {
            return new NormRect(panel.X + 0.014f, panel.Y + 0.342f, panel.W - 0.028f, 0.058f);
        }

        public static NormRect GetSensCloseRect(NormRect panel)
        {
            return new NormRect(panel.X + panel.W - 0.052f, panel.Y + 0.012f, 0.042f, 0.044f);
        }

        public static NormRect GetSensRowMinusRect(NormRect panel, int row)
        {
            float y = panel.Y + 0.068f + row * 0.066f;
            return new NormRect(panel.X + panel.W - 0.155f, y, 0.046f, 0.052f);
        }

        public static NormRect GetSensRowPlusRect(NormRect panel, int row)
        {
            float y = panel.Y + 0.068f + row * 0.066f;
            return new NormRect(panel.X + panel.W - 0.056f, y, 0.046f, 0.052f);
        }

        public static NormRect GetSensAccelRect(NormRect panel)
        {
            return new NormRect(panel.X + 0.014f, panel.Y + 0.272f, (panel.W - 0.038f) * 0.54f, 0.056f);
        }

        public static NormRect GetSensInvertYRect(NormRect panel)
        {
            float w1 = (panel.W - 0.038f) * 0.54f;
            float w2 = (panel.W - 0.038f) - w1;
            return new NormRect(panel.X + 0.024f + w1, panel.Y + 0.272f, w2, 0.056f);
        }
    }
}
