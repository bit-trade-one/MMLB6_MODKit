// Intel HEX reader and the checks that decide what may be written to the MMLB6.
// ASCII only, C# 5.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MMLB6_Flash
{
    class HexFormatException : Exception
    {
        public HexFormatException(string msg) : base(msg) { }
    }

    class FirmwareImage
    {
        // Application area of the PIC18F14K50 behind the HID bootloader (the bootloader is 0x0000-0x0FFF)
        public const int ProgStart = 0x1000;
        public const int ProgEnd = 0x4000;          // exclusive
        // Below 0x1000, a C18 build for the bootloader still emits its own vector stubs at 0x0000-0x001D.
        // The official tool ignores them (they are in the bootloader area). Anything else below 0x1000 is refused.
        public const int StubEnd = 0x0020;
        public const int ConfigStart = 0x300000, ConfigEnd = 0x30000E;

        public byte[] Prog = new byte[ProgEnd - ProgStart];   // 0xFF = blank
        public int ProgBytes;          // bytes given in the hex inside the application area
        public int ProgLast = -1;      // highest address with data
        public int IgnoredStubBytes;   // bytes at 0x0000-0x001F (ignored)
        public Dictionary<int, byte> Config = new Dictionary<int, byte>();

        public static FirmwareImage Load(string path)
        {
            FirmwareImage img = new FirmwareImage();
            for (int i = 0; i < img.Prog.Length; i++) img.Prog[i] = 0xFF;
            Dictionary<int, byte> mem = new Dictionary<int, byte>();
            int upper = 0;
            bool eof = false;
            int lineNo = 0;
            foreach (string raw in File.ReadAllLines(path))
            {
                lineNo++;
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (eof) throw new HexFormatException("line " + lineNo + ": data after the end-of-file record");
                if (line[0] != ':' || line.Length < 11 || (line.Length % 2) != 1)
                    throw new HexFormatException("line " + lineNo + ": not an Intel HEX record");
                byte[] b = new byte[(line.Length - 1) / 2];
                for (int i = 0; i < b.Length; i++)
                {
                    int v;
                    if (!int.TryParse(line.Substring(1 + 2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                        throw new HexFormatException("line " + lineNo + ": bad hex digit");
                    b[i] = (byte)v;
                }
                int n = b[0];
                if (b.Length != n + 5) throw new HexFormatException("line " + lineNo + ": length mismatch");
                int sum = 0;
                foreach (byte x in b) sum += x;
                if ((sum & 0xFF) != 0) throw new HexFormatException("line " + lineNo + ": checksum error");
                int addr = (b[1] << 8) | b[2];
                int type = b[3];
                switch (type)
                {
                    case 0x00:
                        for (int i = 0; i < n; i++)
                        {
                            int a = upper + addr + i;
                            if (mem.ContainsKey(a)) throw new HexFormatException("line " + lineNo + ": address 0x" + a.ToString("X") + " given twice");
                            mem[a] = b[4 + i];
                        }
                        break;
                    case 0x01: eof = true; break;
                    case 0x02: upper = ((b[4] << 8) | b[5]) << 4; break;
                    case 0x04: upper = ((b[4] << 8) | b[5]) << 16; break;
                    case 0x03: case 0x05: break;   // start address: not used on PIC
                    default: throw new HexFormatException("line " + lineNo + ": unknown record type " + type);
                }
            }
            if (!eof) throw new HexFormatException("no end-of-file record (file truncated?)");

            List<string> bad = new List<string>();
            foreach (KeyValuePair<int, byte> kv in mem)
            {
                int a = kv.Key;
                if (a >= ProgStart && a < ProgEnd)
                {
                    img.Prog[a - ProgStart] = kv.Value; img.ProgBytes++;
                    if (a > img.ProgLast) img.ProgLast = a;
                }
                else if (a < StubEnd) img.IgnoredStubBytes++;
                else if (a >= ConfigStart && a < ConfigEnd) img.Config[a] = kv.Value;
                else bad.Add("0x" + a.ToString("X6"));
            }
            if (bad.Count > 0)
            {
                bad.Sort();
                throw new HexFormatException(bad.Count + " byte(s) outside the writable area, first " + bad[0] +
                    " (allowed: 0x1000-0x3FFF; bootloader area, EEPROM and ID locations are refused)");
            }
            if (img.ProgBytes == 0) throw new HexFormatException("no data in the application area 0x1000-0x3FFF");
            if (img.Prog[0] == 0xFF && img.Prog[1] == 0xFF)
                throw new HexFormatException("no reset vector at 0x1000 (not an MMLB6 application hex?)");
            return img;
        }

        // Write range: from 0x1000 to the end of the last 64-byte block that has data
        public int WriteEnd
        {
            get { int e = ((ProgLast + 1 + 63) / 64) * 64; return Math.Min(e, ProgEnd); }
        }
    }
}
