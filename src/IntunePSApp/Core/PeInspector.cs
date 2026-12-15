using System;
using System.Collections.Generic;
using System.Text;

namespace J365.IntunePSApp.Core
{
    /// <summary>The parts of a Windows executable that tell which setup technology built it.</summary>
    internal sealed class PeLayout
    {
        /// <summary>The file has a valid PE header (false for anything else, a text file renamed to .exe included).</summary>
        public bool IsPe { get; init; }
        /// <summary>Names of the sections (".text", ".rsrc", ".wixburn"...).</summary>
        public List<string> Sections { get; init; } = new List<string>();
        /// <summary>Where the data appended after the last section starts (the payload of most setup programs); -1 when there is none.</summary>
        public long OverlayOffset { get; init; } = -1;

        public bool HasSection(string name) => Sections.Exists(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Reads the structure of a PE file (sections, overlay) from its first bytes. Setup technologies leave marks in the
    /// structure that a text of the payload cannot imitate: WiX Burn has a section of its own, NSIS a header right where
    /// the overlay starts, self-extracting archives the signature of their archive.
    /// </summary>
    internal static class PeInspector
    {
        /// <summary>The layout of the file whose first <paramref name="length"/> bytes are in <paramref name="head"/>.</summary>
        public static PeLayout Read(byte[] head, int length, long fileLength)
        {
            try
            {
                if (head == null || length < 0x40 || head[0] != (byte)'M' || head[1] != (byte)'Z') return new PeLayout();
                int pe = BitConverter.ToInt32(head, 0x3C);
                if (pe <= 0 || pe > length - 24 || head[pe] != (byte)'P' || head[pe + 1] != (byte)'E' || head[pe + 2] != 0 || head[pe + 3] != 0) return new PeLayout();
                int sections = BitConverter.ToUInt16(head, pe + 6);
                int optionalSize = BitConverter.ToUInt16(head, pe + 20);
                int table = pe + 24 + optionalSize;
                if (sections <= 0 || sections > 96 || table + sections * 40 > length) return new PeLayout { IsPe = true };

                var names = new List<string>(sections);
                long end = 0;
                for (int i = 0; i < sections; i++)
                {
                    int row = table + i * 40;
                    int nameLength = 0;
                    while (nameLength < 8 && head[row + nameLength] != 0) nameLength++;
                    names.Add(Encoding.ASCII.GetString(head, row, nameLength));
                    long rawSize = BitConverter.ToUInt32(head, row + 16), rawOffset = BitConverter.ToUInt32(head, row + 20);
                    if (rawSize > 0 && rawOffset + rawSize > end) end = rawOffset + rawSize;
                }
                return new PeLayout { IsPe = true, Sections = names, OverlayOffset = end > 0 && end < fileLength ? end : -1 };
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IndexOutOfRangeException)
            {
                return new PeLayout();
            }
        }

        /// <summary>
        /// True when the overlay holds the header NSIS writes where its data starts: the flags, the signature 0xDEADBEEF
        /// and the text "NullsoftInst". The header sits on a 512-byte boundary, right at the start of the overlay.
        /// </summary>
        public static bool HasNsisHeader(ReadOnlySpan<byte> overlay)
        {
            ReadOnlySpan<byte> signature = stackalloc byte[] { 0xEF, 0xBE, 0xAD, 0xDE, (byte)'N', (byte)'u', (byte)'l', (byte)'l', (byte)'s', (byte)'o', (byte)'f', (byte)'t', (byte)'I', (byte)'n', (byte)'s', (byte)'t' };
            return overlay.IndexOf(signature) >= 0;
        }

        /// <summary>True when the data starts with the signature of a 7-Zip archive, or with the configuration block of a 7-Zip SFX.</summary>
        public static bool Starts7Zip(ReadOnlySpan<byte> overlay)
        {
            ReadOnlySpan<byte> archive = stackalloc byte[] { (byte)'7', (byte)'z', 0xBC, 0xAF, 0x27, 0x1C };
            return overlay.StartsWith(archive) || overlay.StartsWith(Encoding.ASCII.GetBytes(";!@Install@!UTF-8!"));
        }

        /// <summary>True when the data starts with the signature of a RAR archive (a WinRAR self-extracting archive).</summary>
        public static bool StartsRar(ReadOnlySpan<byte> overlay)
        {
            ReadOnlySpan<byte> archive = stackalloc byte[] { (byte)'R', (byte)'a', (byte)'r', (byte)'!', 0x1A, 0x07 };
            return overlay.StartsWith(archive);
        }
    }
}
