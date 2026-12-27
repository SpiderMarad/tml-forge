using System;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class EditStudioLayout
    {
        // Shared normalized layout geometry so drawing and touch hit-testing match 1:1 on every screen size.
        public const int ToolbarSlotCount = 9;
        public static readonly string[] ToolbarActionIds = new[]
        {
            "ADD", "SZ-", "SZ+", "KEY", "NAME", "MODE", "CLR", "DEL", "DONE"
        };

        public const int KeyPickerCols = 10;
        public const int KeyPickerRows = 5;

        public static readonly string[] RenameRow1 = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        public static readonly string[] RenameRow2 = new[] { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" };
        public static readonly string[] RenameRow3 = new[] { "A", "S", "D", "F", "G", "H", "J", "K", "L", "-" };
        public static readonly string[] RenameRow4 = new[] { "Z", "X", "C", "V", "B", "N", "M", "_", "BKSP", "CLR" };

        public static NormRect GetToolbarPanelRect()
        {
            return new NormRect(0.11f, 0.135f, 0.78f, 0.135f);
        }

        public static NormRect GetToolbarButtonRect(int slotIndex)
        {
            const float startX = 0.125f;
            const float totalW = 0.750f;
            const float gap = 0.008f;
            float btnW = (totalW - gap * (ToolbarSlotCount - 1)) / ToolbarSlotCount;
            float x = startX + slotIndex * (btnW + gap);
            return new NormRect(x, 0.195f, btnW, 0.062f);
        }

        public static NormRect GetKeyPickerPanelRect()
        {
            return new NormRect(0.08f, 0.285f, 0.84f, 0.575f);
        }

        public static NormRect GetKeyPickerCloseRect()
        {
            return new NormRect(0.825f, 0.298f, 0.080f, 0.052f);
        }

        public static NormRect GetKeyPickerCellRect(int index)
        {
            int row = index / KeyPickerCols;
            int col = index % KeyPickerCols;
            const float startX = 0.095f;
            const float startY = 0.365f;
            const float totalW = 0.810f;
            const float totalH = 0.475f;
            const float gapX = 0.007f;
            const float gapY = 0.012f;
            float cellW = (totalW - gapX * (KeyPickerCols - 1)) / KeyPickerCols;
            float cellH = (totalH - gapY * (KeyPickerRows - 1)) / KeyPickerRows;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        public static NormRect GetRenamePanelRect()
        {
            return new NormRect(0.10f, 0.285f, 0.80f, 0.585f);
        }

        public static NormRect GetRenameKeyRect(int row, int col)
        {
            const float startX = 0.118f;
            const float startY = 0.405f;
            const float totalW = 0.764f;
            const float totalH = 0.355f;
            const float gapX = 0.007f;
            const float gapY = 0.012f;
            float cellW = (totalW - gapX * 9) / 10f;
            float cellH = (totalH - gapY * 3) / 4f;
            return new NormRect(startX + col * (cellW + gapX), startY + row * (cellH + gapY), cellW, cellH);
        }

        public static NormRect GetRenameCancelRect()
        {
            return new NormRect(0.118f, 0.785f, 0.240f, 0.068f);
        }

        public static NormRect GetRenameOkRect()
        {
            return new NormRect(0.642f, 0.785f, 0.240f, 0.068f);
        }

        public static NormRect GetRenameSpaceRect()
        {
            return new NormRect(0.375f, 0.785f, 0.250f, 0.068f);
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
