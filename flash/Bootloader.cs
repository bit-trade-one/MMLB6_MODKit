// Microchip HID bootloader protocol as implemented in the MMLB6 bootloader (0x0000-0x0FFF).
// Confirmed by disassembly (docs memo 9.6 / 9.8):
//   packet: [0] command, [1..4] address (little endian), [5] size, [6..63] data (right-justified:
//           the data occupies the LAST size bytes of the 58-byte field)
//   0x02 QUERY_DEVICE      reply: [1] bytes per packet (58), [2] family (1 = PIC18), then regions
//                          (type, address[4], size[4]) until type 0xFF
//   0x04 ERASE_DEVICE      erases 0x1000-0x3FFF AND the whole EEPROM (settings). No reply
//   0x05 PROGRAM_DEVICE    no reply. Only accepted when the address continues the previous packet
//                          (until PROGRAM_COMPLETE). THE BOOTLOADER DOES NOT CHECK THE ADDRESS RANGE:
//                          an address below 0x1000 would overwrite the bootloader itself.
//   0x06 PROGRAM_COMPLETE  flushes the 16-byte write buffer. No reply
//   0x07 GET_DATA          reply: same header, data right-justified
//   0x08 RESET_DEVICE      RESET instruction -> RCON.RI=0 -> the bootloader starts again (not used)
// ASCII only, C# 5.
using System;
using System.Collections.Generic;

namespace MMLB6_Flash
{
    class BootRegion
    {
        public byte Type; public int Address; public int Size;
    }

    class Bootloader
    {
        public const byte QUERY_DEVICE = 0x02, ERASE_DEVICE = 0x04, PROGRAM_DEVICE = 0x05,
                          PROGRAM_COMPLETE = 0x06, GET_DATA = 0x07;
        const int IoTimeout = 2000;

        HidDevice dev;
        public int BytesPerPacket;
        public byte Family;
        public List<BootRegion> Regions = new List<BootRegion>();

        public Bootloader(HidDevice d) { dev = d; }

        public void Query(int timeoutMs)
        {
            dev.Flush();
            // the same budget for the write: right after ERASE the bootloader takes the packet only when the erase is done
            dev.Write(new byte[] { QUERY_DEVICE }, Math.Max(timeoutMs, IoTimeout));
            byte[] r = dev.ReadReply(QUERY_DEVICE, timeoutMs);
            if (r == null || r.Length < 4) throw new TimeoutException("no reply to QUERY_DEVICE");
            BytesPerPacket = r[1];
            Family = r[2];
            Regions.Clear();
            for (int p = 3; p + 9 <= r.Length; p += 9)
            {
                if (r[p] == 0xFF) break;
                BootRegion g = new BootRegion();
                g.Type = r[p]; g.Address = LE32(r, p + 1); g.Size = LE32(r, p + 5);
                Regions.Add(g);
            }
        }

        // Refuse to touch a device that does not look exactly like the MMLB6 bootloader
        public void CheckExpected()
        {
            if (Family != 0x01) throw new InvalidOperationException("bootloader reports device family " + Family + " (expected 1 = PIC18)");
            if (BytesPerPacket != 58) throw new InvalidOperationException("bootloader reports " + BytesPerPacket + " bytes per packet (expected 58)");
            bool ok = false;
            foreach (BootRegion g in Regions)
                if (g.Type == 0x01 && g.Address == FirmwareImage.ProgStart && g.Address + g.Size == FirmwareImage.ProgEnd) ok = true;
            if (!ok) throw new InvalidOperationException("bootloader program region is not 0x1000-0x3FFF");
        }

        public void Erase()
        {
            // PROGRAM_COMPLETE first: resets the bootloader's "next address" left over from an interrupted run
            // (otherwise our packets would be ignored). With an empty buffer it only writes a row of 0xFF
            // (no change to flash) at the old address, or at 0xFFFFFx (not writable) - see memo 9.8.
            dev.Write(new byte[] { PROGRAM_COMPLETE }, IoTimeout);
            dev.Write(new byte[] { ERASE_DEVICE }, IoTimeout);
            Query(20000);   // the next reply arrives after the erase (flash + 256 EEPROM bytes) has finished
        }

        // Program [start, end) from img in one contiguous sequence (start must be 0x1000)
        public void Program(FirmwareImage img, int end, Action<int> progress)
        {
            if (end > FirmwareImage.ProgEnd) throw new ArgumentException("end");
            int chunk = BytesPerPacket;
            for (int a = FirmwareImage.ProgStart; a < end; a += chunk)
            {
                int n = Math.Min(chunk, end - a);
                if (a < FirmwareImage.ProgStart || a + n > FirmwareImage.ProgEnd) throw new InvalidOperationException("address out of range");   // never write the bootloader
                byte[] p = new byte[64];
                p[0] = PROGRAM_DEVICE; PutLE32(p, 1, a); p[5] = (byte)n;
                Array.Copy(img.Prog, a - FirmwareImage.ProgStart, p, 6 + BytesPerPacket - n, n);
                dev.Write(p, IoTimeout);
                if (progress != null) progress(a + n);
            }
            dev.Write(new byte[] { PROGRAM_COMPLETE }, IoTimeout);
            Query(5000);    // wait until everything has been processed
        }

        public byte[] Read(int address, int length)
        {
            byte[] result = new byte[length];
            dev.Flush();
            for (int off = 0; off < length; off += BytesPerPacket)
            {
                int n = Math.Min(BytesPerPacket, length - off);
                byte[] p = new byte[64];
                p[0] = GET_DATA; PutLE32(p, 1, address + off); p[5] = (byte)n;
                dev.Write(p, IoTimeout);
                byte[] r = dev.ReadReply(GET_DATA, IoTimeout);
                if (r == null) throw new TimeoutException("no reply to GET_DATA at 0x" + (address + off).ToString("X"));
                if (LE32(r, 1) != address + off || r[5] != n) throw new InvalidOperationException("unexpected GET_DATA reply");
                Array.Copy(r, 6 + BytesPerPacket - n, result, off, n);
            }
            return result;
        }

        static int LE32(byte[] b, int i) { return b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24); }
        static void PutLE32(byte[] b, int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); b[i + 2] = (byte)(v >> 16); b[i + 3] = (byte)(v >> 24); }
    }
}
