// The whole sound circuit of the cartridge of "Family Trainer 3: Aerobics Studio", solved node by node, with the equations
// of real transistors (Ebers-Moll). The parts are the ones of the schematic by Krzysiobal. Nothing is adjusted to match a recording.
//   Circuit <beta> <low level of DA1> <phrase.wav of Sean Riddle> <out.f32>     The output is the voltage at the collector of Q4, at 160 kHz.
using System; using System.IO;
public static class Circuit
{
    const int N = 9, VN = 0, VA = 1, VB = 2, VE2 = 3, VC = 4, VE3 = 5, VD = 6, VB4 = 7, VC4 = 8, GND = -1, VCC = -2;
    static double[,] fix = new double[N, N], G = new double[N, N]; static double[] J = new double[N], v = new double[N];
    static double BF = 200; const double BR = 4, VT = 0.02585, IS = 2e-14, Vcc = 5;
    static double Pot(int n) => n == GND ? 0 : n == VCC ? Vcc : v[n];
    static void R(int a, int b, double r) { double g = 1 / r; if (a >= 0) fix[a, a] += g; if (b >= 0) fix[b, b] += g; if (a >= 0 && b >= 0) { fix[a, b] -= g; fix[b, a] -= g; } }
    static readonly double[,] D = new double[3, 3]; static readonly double[] I = new double[3]; static readonly int[] T = new int[3];
    static void Npn(int c, int b, int e)
    {
        double be = Math.Min(Pot(b) - Pot(e), 0.85), bc = Math.Min(Pot(b) - Pot(c), 0.85), ef = Math.Exp(be / VT), er = Math.Exp(bc / VT);
        double gf = IS * ef / VT, gr = IS * er / VT, ibe = IS * (ef - 1) / BF, ibc = IS * (er - 1) / BR, gbe = gf / BF, gbc = gr / BR;
        I[0] = IS * (ef - er) - ibc; I[1] = ibe + ibc; I[2] = -(I[0] + I[1]);
        D[0, 0] = gr + gbc; D[0, 1] = gf - gr - gbc; D[0, 2] = -gf; D[1, 0] = -gbc; D[1, 1] = gbe + gbc; D[1, 2] = -gbe;
        for (int j = 0; j < 3; j++) D[2, j] = -(D[0, j] + D[1, j]);
        T[0] = c; T[1] = b; T[2] = e;
        for (int i = 0; i < 3; i++) if (T[i] >= 0) { double r = I[i]; for (int j = 0; j < 3; j++) if (T[j] >= 0) { G[T[i], T[j]] += D[i, j]; r -= D[i, j] * v[T[j]]; } J[T[i]] -= r; }
    }
    static readonly double[] x = new double[N];
    static void Solve()
    {
        for (int i = 0; i < N; i++)
        {
            int p = i; for (int k = i + 1; k < N; k++) if (Math.Abs(G[k, i]) > Math.Abs(G[p, i])) p = k;
            if (p != i) { for (int j = i; j < N; j++) (G[i, j], G[p, j]) = (G[p, j], G[i, j]); (J[i], J[p]) = (J[p], J[i]); }
            for (int k = i + 1; k < N; k++) { double f = G[k, i] / G[i, i]; if (f != 0) { for (int j = i; j < N; j++) G[k, j] -= f * G[i, j]; J[k] -= f * J[i]; } }
        }
        for (int i = N - 1; i >= 0; i--) { double s = J[i]; for (int j = i + 1; j < N; j++) s -= G[i, j] * x[j]; x[i] = s / G[i, i]; }
    }
    public static void Main(string[] a)
    {
        Array.Clear(fix, 0, N * N);
        var inv = System.Globalization.CultureInfo.InvariantCulture; BF = double.Parse(a[0], inv); double low = double.Parse(a[1], inv);
        var wav = File.ReadAllBytes(a[2]); int n = (wav.Length - 44) / 2; const double h = 1.0 / 640000, load = 1200 + 470;
        R(VN, VA, 15e3); R(VA, VB, 15e3); R(VE2, GND, 15e3); R(VE2, VC, 15e3); R(VE3, GND, 15e3); R(VD, VB4, 15e3); R(VB4, VC4, 270e3);
        int[] ca = { VA, VB, VC, VE3 }, cb = { VE2, GND, GND, VD }; double[] cc = { 6.8e-9, 1.5e-9, 3.3e-9, 100e-9 }, u = { 0.62, 2.45, 1.8, 0.6 };
        v = new[] { 2.5, 2.46, 2.45, 1.83, 1.8, 1.2, 0.65, 0.65, 3.0 }; double supply = 4.8, rest = 3.0; // C11, and the coupling to the console
        using var o = new BinaryWriter(File.Create(a[3])); double mn = 9, mx = 0;
        for (int s = -3000; s < n; s++) // 0.3 s to settle
        {
            int amp = s < 0 ? 0 : (int)Math.Round(BitConverter.ToInt16(wav, 44 + s * 2) / 512.0); int len = Math.Min(Math.Abs(amp), 63);
            for (int k = 0; k < 64; k++)
            {
                bool up = amp > 0 && k < len, dn = amp < 0 && k < len;
                for (int it = 0; it < 40; it++)
                {
                    Array.Copy(fix, G, N * N); Array.Clear(J, 0, N);
                    G[VN, VN] += 2 / 560.0; J[VN] += Vcc / 560;                                     // R6, R2
                    if (up) { G[VN, VN] += 1 / 1000.0; J[VN] += (Vcc - 0.1) / 1000; }               // Q1 closed, R5
                    if (dn) { G[VN, VN] += 1 / 390.0; J[VN] += (0.7 + low) / 390; }                 // D1, R3
                    G[VC4, VC4] += 1 / 1000.0 + 1 / load; J[VC4] += supply / 1000 + rest / load;    // R13, and R16 + R17
                    for (int c = 0; c < 4; c++) { double g = cc[c] / h; int p = ca[c], q = cb[c]; G[p, p] += g; J[p] += g * u[c]; if (q >= 0) { G[q, q] += g; G[p, q] -= g; G[q, p] -= g; J[q] -= g * u[c]; } }
                    Npn(VCC, VB, VE2); Npn(VCC, VC, VE3); Npn(VC4, VB4, GND); Solve();
                    double e = 0; for (int i = 0; i < N; i++) { double d = Math.Clamp(x[i] - v[i], -0.15, 0.15); v[i] += d; e = Math.Max(e, Math.Abs(d)); }
                    if (e < 1e-5) break;
                }
                for (int c = 0; c < 4; c++) u[c] = v[ca[c]] - (cb[c] >= 0 ? v[cb[c]] : 0);
                supply += ((Vcc - supply) / 100 - (supply - v[VC4]) / 1000) * h / 47e-6; rest += (v[VC4] - rest) * h * (s < -1000 ? 200 : 20);
                if (s >= 0) { mn = Math.Min(mn, v[VC4]); mx = Math.Max(mx, v[VC4]); if ((k & 3) == 3) o.Write((float)v[VC4]); }
            }
        }
        Console.WriteLine($"beta {BF} : at rest {rest:F2} V, supply of Q4 {supply:F2} V, while it talks {mn:F2} to {mx:F2} V");
    }
}
