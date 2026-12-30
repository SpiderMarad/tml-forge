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
            "ADD", "SZ-", "SZ+", "KEY", "NAME", "MODE",
            "CLR", "SHP", "SNAP", "RST", "DEL", "DONE"
        };

        public const int KeyPickerCols = 10;
        public const int KeyPickerRows = 5;

        public static readonly string[] RenameRow1 = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        public static readonly string[] RenameRow2 = new[] { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" };
        public static readonly string[] RenameRow3 = new[] { "A", "S", "D", "F", "G", "H", "J", "K", "L", "-" };
        public static readonly string[] RenameRow4 = new[] { "Z", "X", "C", "V", "B", "N", "M", "_", "BKSP", "CLR" };

        public static NormRect GetToolbarPanelRect()
        {
            return new NormRect(0.14f, 0.125f, 0.72f, 0.185f);
        }

        public static NormRect GetToolbarButtonRect(int slotIndex)
        {
            int row = slotIndex / ToolbarCols;
            int col = slotIndex % ToolbarCols;
            const float startX = 0.154f;
            const float totalW = 0.692f;
            const float gapX = 0.008f;
            float btnW = (totalW - gapX * (ToolbarCols - 1)) / ToolbarCols;
            float x = startX + col * (btnW + gapX);
            float y = row == 0 ? 0.175f : 0.241f;
            return new NormRect(x, y, btnW, 0.056f);
        }

        public static NormRect GetKeyPickerPanelRect()
        {
            return new NormRect(0.08f, 0.322f, 0.84f, 0.560f);
        }

        public static NormRect GetKeyPickerCloseRect()
        {
            return new NormRect(0.825f, 0.334f, 0.080f, 0.050f);
        }

        public static NormRect GetKeyPickerCellRect(int index)
        {
            int row = index / KeyPickerCols;
            int col = index % KeyPickerCols;
            const float startX = 0.095f;
            const float startY = 0.398f;
            const float totalW = 0.810f;
            const float totalH = 0.466f;
            const float gapX = 0.007f;
            const float gapY = 0.011f;
            float cellW = (totalW - gapX * (KeyPickerCols - 1)) / KeyPickerCols;
            float cellH = (totalH - gapY * (KeyPickerRows - 1)) / KeyPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        // Top-anchored Rename panel so live input box + action bar always stay above the Android soft keyboard!
        public static NormRect GetRenamePanelRect()
        {
            return new NormRect(0.10f, 0.055f, 0.80f, 0.825f);
        }

        public static NormRect GetRenamePreviewRect()
        {
            return new NormRect(0.118f, 0.125f, 0.764f, 0.095f);
        }

        public static NormRect GetRenameCancelRect()
        {
            return new NormRect(0.118f, 0.238f, 0.165f, 0.075f);
        }

        public static NormRect GetRenameNativeKbRect()
        {
            return new NormRect(0.293f, 0.238f, 0.190f, 0.075f);
        }

        public static NormRect GetRenameSpaceRect()
        {
            return new NormRect(0.493f, 0.238f, 0.165f, 0.075f);
        }

        public static NormRect GetRenameOkRect()
        {
            return new NormRect(0.668f, 0.238f, 0.214f, 0.075f);
        }

        public static NormRect GetRenameKeyRect(int row, int col)
        {
            const float startX = 0.118f;
            const float startY = 0.340f;
            const float totalW = 0.764f;
            const float totalH = 0.510f;
            const float gapX = 0.007f;
            const float gapY = 0.012f;
            float cellW = (totalW - gapX * 9) / 10f;
            float cellH = (totalH - gapY * 3) / 4f;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        public static string GetRenameKeyLabel(int row, int col)
        {
            return row switch
            {
                0 => RenameRow1[col],
                1 => RenameRow2[col],
                2 => RenameRow3[col],
                _ => RenameRow4[col]
            };
        }
    }
}
