// MMLB6_Flash: command line firmware writer for the MMLB6 LED controller (for people and AI agents).
// Output is plain ASCII. The last line is "RESULT: OK ..." or "RESULT: FAIL ...".
// ASCII only, C# 5.
using System;
using System.Collections.Generic;
using System.Threading;

namespace MMLB6_Flash
{
    static class Program
    {
        const ushort APP_VID = 0x22EA, APP_PID = 0x0088;     // MMLB6 application firmware
        const ushort BOOT_VID = 0x04D8, BOOT_PID = 0x003C;   // HID bootloader

        // exit codes
        const int EXIT_OK = 0, EXIT_ERROR = 1, EXIT_NO_DEVICE = 2, EXIT_WRITE_FAILED = 3, EXIT_BAD_HEX = 4, EXIT_VERSION_MISMATCH = 5;

        const string USAGE =
@"MMLB6_Flash - firmware writer for the MMLB6 LED controller

usage:
  MMLB6_Flash status                 show which device is connected (application / bootloader / none)
  MMLB6_Flash version                read the firmware version (application mode)
  MMLB6_Flash check <hex>            check a hex file without a device
  MMLB6_Flash boot [--timeout S]     application -> bootloader (command 0x55) and wait for the bootloader
  MMLB6_Flash write <hex> [--expect-version V] [--no-wait] [--timeout S]
                                     erase, write and verify 0x1000-0x3FFF, then wait until the USB cable
                                     is unplugged and plugged in again, and read the version
  MMLB6_Flash verify <hex>           compare the device with a hex file (bootloader mode)
  MMLB6_Flash wait app|boot [--timeout S]
                                     wait until the device appears in that mode

notes:
  - The bootloader erases the EEPROM (all LED settings) together with the program. Export the settings
    with the configuration tool first if you need them.
  - After writing, the board stays in bootloader mode until the USB cable is unplugged and plugged in again
    (a software reset cannot start the application with this bootloader).
  - Close the configuration tool while using this program.
  - Only 0x1000-0x3FFF is written. The bootloader area, configuration bits and EEPROM are never written.

exit codes: 0 ok, 1 error, 2 device not found / timeout, 3 write or verify failed (do NOT unplug; run write
again), 4 bad hex file, 5 version after restart differs from --expect-version";

        static int Main(string[] args)
        {
            // .NET exception messages in English (ASCII), not in the Windows display language
            Thread.CurrentThread.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                return Run(args);
            }
            catch (HexFormatException e) { return Fail(EXIT_BAD_HEX, "bad hex file: " + e.Message); }
            catch (OperationCanceledException) { return Fail(EXIT_ERROR, "USB communication was interrupted (device unplugged or reset?)"); }
            catch (System.IO.IOException e) { return Fail(EXIT_ERROR, "USB communication error (device unplugged or reset?): " + e.Message); }
            catch (Exception e) { return Fail(EXIT_ERROR, e.GetType().Name + ": " + e.Message); }
        }

        static int Run(string[] args)
        {
            if (args.Length == 0 || args[0] == "-h" || args[0] == "--help" || args[0] == "help")
            {
                Console.WriteLine(USAGE);
                return args.Length == 0 ? EXIT_ERROR : EXIT_OK;
            }
            List<string> pos = new List<string>();
            string expectVersion = null;
            bool noWait = false;
            int timeoutS = -1;
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--expect-version" && i + 1 < args.Length) expectVersion = args[++i];
                else if (args[i] == "--no-wait") noWait = true;
                else if (args[i] == "--timeout" && i + 1 < args.Length) timeoutS = int.Parse(args[++i]);
                else if (args[i].StartsWith("--")) return Fail(EXIT_ERROR, "unknown option " + args[i]);
                else pos.Add(args[i]);
            }
            switch (args[0])
            {
                case "status": return CmdStatus();
                case "version": return CmdVersion();
                case "check": if (pos.Count != 1) break; return CmdCheck(pos[0]);
                case "boot": return CmdBoot(timeoutS < 0 ? 15 : timeoutS);
                case "write": if (pos.Count != 1) break; return CmdWrite(pos[0], expectVersion, noWait, timeoutS < 0 ? 300 : timeoutS);
                case "verify": if (pos.Count != 1) break; return CmdVerify(pos[0]);
                case "wait":
                    if (pos.Count != 1 || (pos[0] != "app" && pos[0] != "boot")) break;
                    return CmdWait(pos[0] == "app", timeoutS < 0 ? 300 : timeoutS);
            }
            Console.WriteLine(USAGE);
            return Fail(EXIT_ERROR, "bad arguments");
        }

        // ---------------- commands ----------------

        static int CmdStatus()
        {
            int nApp = HidDevice.Enumerate(APP_VID, APP_PID).Count;
            int nBoot = HidDevice.Enumerate(BOOT_VID, BOOT_PID).Count;
            if (nApp + nBoot > 1) return Fail(EXIT_ERROR, "more than one MMLB6 device is connected (application " + nApp + ", bootloader " + nBoot + ")");
            if (nApp == 1)
            {
                string v = ReadVersion();
                return Ok("application mode, firmware version " + v);
            }
            if (nBoot == 1)
            {
                using (HidDevice d = OpenSingle(BOOT_VID, BOOT_PID))
                {
                    Bootloader b = new Bootloader(d);
                    b.Query(2000);
                    foreach (BootRegion g in b.Regions)
                        Console.WriteLine("  region type " + g.Type + ": 0x" + g.Address.ToString("X6") + " size 0x" + g.Size.ToString("X"));
                }
                return Ok("bootloader mode");
            }
            return Fail(EXIT_NO_DEVICE, "no MMLB6 device found");
        }

        static int CmdVersion()
        {
            if (HidDevice.Enumerate(APP_VID, APP_PID).Count == 0)
            {
                if (HidDevice.Enumerate(BOOT_VID, BOOT_PID).Count > 0)
                    return Fail(EXIT_NO_DEVICE, "the device is in bootloader mode (unplug and plug in the USB cable to start the application)");
                return Fail(EXIT_NO_DEVICE, "no MMLB6 device found");
            }
            return Ok("firmware version " + ReadVersion());
        }

        static int CmdCheck(string hex)
        {
            FirmwareImage img = FirmwareImage.Load(hex);
            PrintImage(img);
            return Ok("hex file can be written");
        }

        static int CmdBoot(int timeoutS)
        {
            if (HidDevice.Enumerate(BOOT_VID, BOOT_PID).Count == 1) return Ok("already in bootloader mode");
            EnterBootloader();
            if (!WaitFor(BOOT_VID, BOOT_PID, timeoutS)) return Fail(EXIT_NO_DEVICE, "bootloader did not appear within " + timeoutS + " s");
            return Ok("bootloader mode");
        }

        static int CmdWrite(string hex, string expectVersion, bool noWait, int timeoutS)
        {
            FirmwareImage img = FirmwareImage.Load(hex);   // check the file before touching the device
            PrintImage(img);

            int nApp = HidDevice.Enumerate(APP_VID, APP_PID).Count;
            int nBoot = HidDevice.Enumerate(BOOT_VID, BOOT_PID).Count;
            if (nApp + nBoot > 1) return Fail(EXIT_ERROR, "more than one MMLB6 device is connected");
            if (nApp + nBoot == 0) return Fail(EXIT_NO_DEVICE, "no MMLB6 device found");
            if (nApp == 1)
            {
                Console.WriteLine("current firmware version: " + ReadVersion());
                Console.WriteLine("entering bootloader mode ...");
                EnterBootloader();
                if (!WaitFor(BOOT_VID, BOOT_PID, 15)) return Fail(EXIT_NO_DEVICE, "bootloader did not appear within 15 s");
            }

            using (HidDevice d = OpenSingle(BOOT_VID, BOOT_PID))
            {
                Bootloader b = new Bootloader(d);
                b.Query(2000);
                b.CheckExpected();
                // From the erase on, the application area is blank or partly written: every failure is exit 3
                // and the board must stay plugged in (unplugging would start a broken application).
                try
                {
                    Console.WriteLine("erasing (program area and EEPROM settings) ...");
                    b.Erase();
                    int end = img.WriteEnd;
                    Console.WriteLine("writing 0x1000-0x" + (end - 1).ToString("X4") + " ...");
                    b.Program(img, end, null);
                    Console.WriteLine("verifying 0x1000-0x3FFF ...");
                    int bad = VerifyProgram(b, img);
                    if (bad != 0) return Fail(EXIT_WRITE_FAILED, "verify failed (" + bad + " bytes differ; do NOT unplug; run write again)");
                }
                catch (Exception e)
                {
                    string why = e is OperationCanceledException ? "USB communication was interrupted" : e.GetType().Name + ": " + e.Message;
                    return Fail(EXIT_WRITE_FAILED, "write failed after erase: " + why + " (do NOT unplug; run write again)");
                }
                try { CompareConfig(b, img); }
                catch (Exception e) { Console.WriteLine("NOTE: could not read the config bits: " + e.Message); }
            }
            Console.WriteLine("write and verify OK");

            if (noWait)
                return Ok("written and verified; unplug and plug in the USB cable, then run: MMLB6_Flash wait app");

            Console.WriteLine("ACTION: unplug the USB cable and plug it in again (waiting up to " + timeoutS + " s)");
            if (!WaitFor(APP_VID, APP_PID, timeoutS))
                return Fail(EXIT_NO_DEVICE, "written and verified, but the application did not appear within " + timeoutS + " s");
            return CheckVersionAfterRestart(expectVersion);
        }

        static int CmdVerify(string hex)
        {
            FirmwareImage img = FirmwareImage.Load(hex);
            if (HidDevice.Enumerate(BOOT_VID, BOOT_PID).Count != 1)
                return Fail(EXIT_NO_DEVICE, "the device must be in bootloader mode (MMLB6_Flash boot)");
            using (HidDevice d = OpenSingle(BOOT_VID, BOOT_PID))
            {
                Bootloader b = new Bootloader(d);
                b.Query(2000);
                b.CheckExpected();
                int bad = VerifyProgram(b, img);
                CompareConfig(b, img);
                if (bad != 0) return Fail(EXIT_WRITE_FAILED, bad + " bytes differ");
            }
            return Ok("device matches the hex file (0x1000-0x3FFF)");
        }

        static int CmdWait(bool app, int timeoutS)
        {
            if (app)
            {
                if (!WaitFor(APP_VID, APP_PID, timeoutS)) return Fail(EXIT_NO_DEVICE, "application did not appear within " + timeoutS + " s");
                return CheckVersionAfterRestart(null);
            }
            if (!WaitFor(BOOT_VID, BOOT_PID, timeoutS)) return Fail(EXIT_NO_DEVICE, "bootloader did not appear within " + timeoutS + " s");
            return Ok("bootloader mode");
        }

        // ---------------- helpers ----------------

        static void PrintImage(FirmwareImage img)
        {
            Console.WriteLine("hex: " + img.ProgBytes + " bytes in 0x1000-0x" + img.ProgLast.ToString("X4") +
                              " (free after it: " + (FirmwareImage.ProgEnd - 1 - img.ProgLast) + " bytes)");
            if (img.IgnoredStubBytes > 0)
                Console.WriteLine("hex: " + img.IgnoredStubBytes + " bytes at 0x0000-0x001F ignored (bootloader area)");
            if (img.Config.Count > 0)
                Console.WriteLine("hex: " + img.Config.Count + " configuration bytes (not written, compared only)");
        }

        static int VerifyProgram(Bootloader b, FirmwareImage img)
        {
            byte[] dev = b.Read(FirmwareImage.ProgStart, FirmwareImage.ProgEnd - FirmwareImage.ProgStart);
            int bad = 0, first = -1;
            for (int i = 0; i < dev.Length; i++)
                if (dev[i] != img.Prog[i]) { bad++; if (first < 0) first = i; }
            if (bad != 0)
                Console.WriteLine("verify: " + bad + " bytes differ, first at 0x" + (FirmwareImage.ProgStart + first).ToString("X4") +
                                  " (device 0x" + dev[first].ToString("X2") + ", hex 0x" + img.Prog[first].ToString("X2") + ")");
            return bad;
        }

        // Configuration bits are never written. Report if the hex expects something else (information only;
        // the bootloader reads 0x300004 and 0x300007 as 0xFF, and unimplemented bits may differ).
        static void CompareConfig(Bootloader b, FirmwareImage img)
        {
            if (img.Config.Count == 0) return;
            byte[] cfg = b.Read(FirmwareImage.ConfigStart, FirmwareImage.ConfigEnd - FirmwareImage.ConfigStart);
            List<string> diff = new List<string>();
            foreach (KeyValuePair<int, byte> kv in img.Config)
            {
                if (kv.Key == 0x300004 || kv.Key == 0x300007) continue;
                byte dv = cfg[kv.Key - FirmwareImage.ConfigStart];
                if (dv != kv.Value) diff.Add(kv.Key.ToString("X6") + " device " + dv.ToString("X2") + " hex " + kv.Value.ToString("X2"));
            }
            if (diff.Count == 0) Console.WriteLine("config bits: same as the hex file");
            // On the MMLB6 boards checked so far, 0x300002 (device 21, hex 01) and 0x300008 (device 00, hex 03) differ:
            // the factory config bits are kept because config bits are never written. This is normal.
            else Console.WriteLine("NOTE: config bits on the device differ from the hex file (never written; normal on MMLB6 for 300002/300008): " +
                                   string.Join(", ", diff.ToArray()));
        }

        static int CheckVersionAfterRestart(string expect)
        {
            Thread.Sleep(500);   // let the firmware finish its start-up
            string v = ReadVersion();
            if (expect != null && v != expect)
                return Fail(EXIT_VERSION_MISMATCH, "application started, firmware version " + v + " (expected " + expect + ")");
            return Ok("application started, firmware version " + v);
        }

        static HidDevice OpenSingle(ushort vid, ushort pid)
        {
            List<HidDeviceInfo> l = HidDevice.Enumerate(vid, pid);
            if (l.Count != 1) throw new InvalidOperationException(l.Count == 0 ? "device not found" : "more than one device found");
            return HidDevice.Open(l[0].Path);
        }

        static string ReadVersion()
        {
            using (HidDevice d = OpenSingle(APP_VID, APP_PID))
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    d.Flush();
                    byte[] p = new byte[64];
                    for (int i = 1; i < p.Length; i++) p[i] = 0xFF;
                    p[0] = 0x56;    // get firmware version
                    d.Write(p, 2000);
                    byte[] r = d.ReadReply(0x56, 1000);
                    if (r == null) continue;
                    int n = 1;
                    while (n < r.Length && r[n] != 0x00 && r[n] != 0xFF && r[n] >= 0x20 && r[n] < 0x7F) n++;
                    return System.Text.Encoding.ASCII.GetString(r, 1, n - 1);
                }
            }
            throw new TimeoutException("no reply to the version request (0x56)");
        }

        static void EnterBootloader()
        {
            using (HidDevice d = OpenSingle(APP_VID, APP_PID))
            {
                byte[] p = new byte[64];
                for (int i = 1; i < p.Length; i++) p[i] = 0xFF;
                p[0] = 0x55;    // soft reset -> bootloader (RCON.RI=0)
                try { d.Write(p, 2000); } catch (Exception) { }   // the device may disappear immediately
            }
        }

        // Wait until exactly one device with vid/pid is present (polling every 250 ms)
        static bool WaitFor(ushort vid, ushort pid, int timeoutS)
        {
            DateTime end = DateTime.Now.AddSeconds(timeoutS);
            while (DateTime.Now < end)
            {
                if (HidDevice.Enumerate(vid, pid).Count == 1)
                {
                    Thread.Sleep(300);   // let Windows finish setting up the device
                    if (HidDevice.Enumerate(vid, pid).Count == 1) return true;
                }
                Thread.Sleep(250);
            }
            return false;
        }

        static int Ok(string msg) { Console.WriteLine("RESULT: OK " + msg); return EXIT_OK; }
        static int Fail(int code, string msg) { Console.WriteLine("RESULT: FAIL " + msg); return code; }
    }
}
