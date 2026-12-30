using System;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class EditStudioLayout
    {
        // Shared normalized layout geometry so drawing and touch hit-testing match 1:1 on every screen size.
        public const int ToolbarCols = 6;
        public const int ToolbarRows = 2;
        public const int ToolbarSlotCount = 12;
        public static readonly string[] ToolbarActionIds = new[]
        {
            "ADD", "SZ-", "SZ+", "KEY", "NAME", "ICON",
            "MODE", "CLR", "SHP", "SNAP", "DEL", "DONE"
        };

        public const int KeyPickerCols = 10;
        public const int KeyPickerRows = 5;

        public const int IconPickerCols = 6;
        public const int IconPickerRows = 4;

        public static NormRect GetToolbarPanelRect()
        {
            return new NormRect(0.13f, 0.115f, 0.74f, 0.205f);
        }

        public static NormRect GetToolbarResetRect()
        {
            return new NormRect(0.775f, 0.125f, 0.082f, 0.044f);
        }

        public static NormRect GetToolbarButtonRect(int slotIndex)
        {
            int row = slotIndex / ToolbarCols;
            int col = slotIndex % ToolbarCols;
            const float startX = 0.145f;
            const float totalW = 0.710f;
            const float gapX = 0.008f;
            float btnW = (totalW - gapX * (ToolbarCols - 1)) / ToolbarCols;
            float x = startX + col * (btnW + gapX);
            float y = row == 0 ? 0.180f : 0.248f;
            return new NormRect(x, y, btnW, 0.058f);
        }

        public static NormRect GetKeyPickerPanelRect()
        {
            return new NormRect(0.08f, 0.332f, 0.84f, 0.560f);
        }

        public static NormRect GetKeyPickerCloseRect()
        {
            return new NormRect(0.825f, 0.344f, 0.080f, 0.050f);
        }

        public static NormRect GetKeyPickerCellRect(int index)
        {
            int row = index / KeyPickerCols;
            int col = index % KeyPickerCols;
            const float startX = 0.095f;
            const float startY = 0.408f;
            const float totalW = 0.810f;
            const float totalH = 0.466f;
            const float gapX = 0.007f;
            const float gapY = 0.011f;
            float cellW = (totalW - gapX * (KeyPickerCols - 1)) / KeyPickerCols;
            float cellH = (totalH - gapY * (KeyPickerRows - 1)) / KeyPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        public static NormRect GetIconPickerPanelRect()
        {
            return new NormRect(0.12f, 0.332f, 0.76f, 0.555f);
        }

        public static NormRect GetIconPickerCloseRect()
        {
            return new NormRect(0.785f, 0.344f, 0.080f, 0.050f);
        }

        public static NormRect GetIconPickerCellRect(int index)
        {
            int row = index / IconPickerCols;
            int col = index % IconPickerCols;
            const float startX = 0.140f;
            const float startY = 0.408f;
            const float totalW = 0.720f;
            const float totalH = 0.456f;
            const float gapX = 0.012f;
            const float gapY = 0.016f;
            float cellW = (totalW - gapX * (IconPickerCols - 1)) / IconPickerCols;
            float cellH = (totalH - gapY * (IconPickerRows - 1)) / IconPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        // Sleek, compact top-only Rename bar (leaves entire bottom 75% completely clear for Android keyboard!)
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
    }
}
