using System;
using System.Collections.Generic;

namespace Thock
{
    public enum KeyCategory
    {
        Normal,
        Big,
        Enter,
        Space
    }

    public struct KeyInfo
    {
        /// <summary>Horizontal position on a laptop keyboard, 0 = far left, 1 = far right.</summary>
        public readonly double X;
        /// <summary>Keyboard row index, 0 = top function row, 5 = bottom space row.</summary>
        public readonly int Row;
        /// <summary>0 = rigid outer bezel/edge, 1 = flexible center of the alpha block.</summary>
        public readonly double CenterFlex;
        public readonly KeyCategory Category;

        public KeyInfo(double x, int row, double centerFlex, KeyCategory category)
        {
            X = x;
            Row = row;
            CenterFlex = centerFlex;
            Category = category;
        }
    }

    /// <summary>Maps Windows virtual key codes (+ extended bit 0x100) to position, row flex, and sound category.</summary>
    public static class KeyLayout
    {
        private const int ExtBit = 0x100;
        private static readonly Dictionary<int, KeyInfo> Table = BuildTable();
        private static readonly KeyInfo DefaultInfo = new KeyInfo(0.5, 3, 0.7, KeyCategory.Normal);

        public static KeyInfo Info(int code)
        {
            KeyInfo info;
            if (Table.TryGetValue(code, out info)) return info;
            if (Table.TryGetValue(code & 0xFF, out info)) return info;
            return DefaultInfo;
        }

        private static double ComputeFlex(double x, int row)
        {
            double fx = 1.0 - Math.Min(1.0, Math.Abs(x - 0.48) / 0.52);
            double fy = 1.0 - Math.Min(1.0, Math.Abs(row - 2.7) / 3.0);
            double flex = 0.55 * fx + 0.45 * fy;
            if (flex < 0.0) return 0.0;
            if (flex > 1.0) return 1.0;
            return flex;
        }

        private static Dictionary<int, KeyInfo> BuildTable()
        {
            int[][] rowCodes = new int[][]
            {
                // Row 0: Esc, F1..F12, Delete
                new int[] { 0x1B, 0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B, 0x2E | ExtBit },
                // Row 1: `, 1..0, -, =, Backspace
                new int[] { 0xC0, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0xBD, 0xBB, 0x08 },
                // Row 2: Tab, Q..P, [, ], backslash
                new int[] { 0x09, 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4F, 0x50, 0xDB, 0xDD, 0xDC },
                // Row 3: CapsLock, A..L, ;, ', Enter
                new int[] { 0x14, 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B, 0x4C, 0xBA, 0xDE, 0x0D },
                // Row 4: LShift, Z..M, comma, period, slash, RShift
                new int[] { 0xA0, 0x5A, 0x58, 0x43, 0x56, 0x42, 0x4E, 0x4D, 0xBC, 0xBE, 0xBF, 0xA1 },
                // Row 5: LCtrl, LWin, LAlt, Space, RAlt, Apps, RCtrl, Left, Up, Right
                new int[] { 0xA2, 0x5B | ExtBit, 0xA4, 0x20, 0xA5 | ExtBit, 0x5D | ExtBit, 0xA3 | ExtBit, 0x25 | ExtBit, 0x26 | ExtBit, 0x27 | ExtBit }
            };

            double[][] rowWidths = new double[][]
            {
                new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5 },
                new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2 },
                new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5 },
                new double[] { 1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25 },
                new double[] { 2.25, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.75 },
                new double[] { 1.25, 1.25, 1.25, 5.25, 1.25, 1.25, 1.25, 1, 1, 1 }
            };

            var t = new Dictionary<int, KeyInfo>();
            for (int r = 0; r < rowCodes.Length; r++)
            {
                double total = 0;
                for (int c = 0; c < rowWidths[r].Length; c++) total += rowWidths[r][c];
                double acc = 0;
                for (int c = 0; c < rowCodes[r].Length; c++)
                {
                    int code = rowCodes[r][c];
                    double w = rowWidths[r][c];
                    double x = (acc + w / 2.0) / total;
                    t[code] = new KeyInfo(x, r, ComputeFlex(x, r), Categorize(code));
                    acc += w;
                }
            }

            // Down arrow sits directly under Up arrow
            KeyInfo upInfo;
            if (t.TryGetValue(0x26 | ExtBit, out upInfo))
            {
                t[0x28 | ExtBit] = upInfo;
                t[0x28] = upInfo;
            }
            // Non-extended arrows / Delete fallback
            t[0x25] = t[0x25 | ExtBit];
            t[0x26] = t[0x26 | ExtBit];
            t[0x27] = t[0x27 | ExtBit];
            t[0x2E] = t[0x2E | ExtBit];

            // Generic modifier codes
            t[0x10] = t[0xA0];
            t[0x11] = t[0xA2];
            t[0x12] = t[0xA4];
            t[0xA1 | ExtBit] = t[0xA1];

            // Nav cluster
            int[] nav = new int[] { 0x2D, 0x24, 0x23, 0x21, 0x22, 0x2C, 0x13 };
            for (int i = 0; i < nav.Length; i++)
            {
                KeyInfo ni = new KeyInfo(0.95, 1, 0.1, KeyCategory.Normal);
                t[nav[i]] = ni;
                t[nav[i] | ExtBit] = ni;
            }

            // Numpad keys on far right
            for (int vk = 0x60; vk <= 0x6F; vk++)
            {
                KeyCategory cat = (vk == 0x60) ? KeyCategory.Big : KeyCategory.Normal;
                t[vk] = new KeyInfo(0.96, 3, 0.15, cat);
            }
            t[0x90] = new KeyInfo(0.94, 1, 0.1, KeyCategory.Normal);
            t[0x90 | ExtBit] = t[0x90];
            t[0x0D | ExtBit] = new KeyInfo(1.0, 4, 0.08, KeyCategory.Enter);

            return t;
        }

        private static KeyCategory Categorize(int code)
        {
            int vk = code & 0xFF;
            if (vk == 0x20) return KeyCategory.Space;
            if (vk == 0x0D) return KeyCategory.Enter;
            if (vk == 0x08 || vk == 0x09 || vk == 0x14 || vk == 0xA0 || vk == 0xA1 || vk == 0x10)
                return KeyCategory.Big;
            return KeyCategory.Normal;
        }
    }
}
