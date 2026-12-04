// Controller input (XInput).

using System;
using System.Runtime.InteropServices;

namespace JackboxPartyLauncher
{
    // Xbox (and other XInput) controllers
    static class Pad
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct State { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int Get14(int i, out State s);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int Get910(int i, out State s);
        public const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Start = 0x0010, Back = 0x0020,
            LS = 0x0040, RS = 0x0080, LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
        static int dll; // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
        public static bool Read(int i, out State s)
        {
            s = new State();
            if (dll < 0) return false;
            try
            {
                if (dll == 0 || dll == 1) { try { bool ok = Get14(i, out s) == 0; dll = 1; return ok; } catch (DllNotFoundException) { if (dll == 1) throw; dll = 2; } }
                bool ok2 = Get910(i, out s) == 0; dll = 2; return ok2;
            }
            catch (Exception ex) { dll = -1; Paths.Trace("no controller support here: " + ex.GetType().Name); return false; }
        }
    }
}
