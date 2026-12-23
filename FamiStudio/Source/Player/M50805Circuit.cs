using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : the sound circuit of the cartridge of "Family Trainer 3 :
    // Aerobics Studio" (Bandai), between the M50805 and the console.
    //
    // The M50805 has no DAC. Every 100 us, one of its 2 pins (DA0 for positive values, DA1 for negative
    // ones) goes low for 0 to 63 clocks of its 640 kHz clock. The board turns these pulses into sound,
    // with 4 transistors (parts from the schematic traced by Krzysiobal) :
    //
    //   DA0 -> Q1 + 1k to 5V, DA1 -> diode + 390, both on a 560 / 560 divider : 3 levels.
    //   15k, 15k, 6.8n, 1.5n and Q2, then 15k, 3.3n and Q3 : 3 poles, a Butterworth filter at 3.3 kHz.
    //   100n and 15k : cuts the bass at 106 Hz.
    //   Q4, with 270k from the collector to the base : inverts, and it is overdriven by the loud parts.
    //
    // This is a fast version of a complete simulation of the circuit ("M50805 cartridge circuit" in
    // Tests and tools). The filters are linear, solved exactly for 4 clocks at a time, and Q4 is a table made
    // with the same transistor equations (Ebers-Moll). No value is adjusted, except the gain of
    // the transistors (2SC2603, sold with a gain from 90 to 800), where 500 is close to the real cartridge.
    // ------------------------------------------------------------------------------------
    public class M50805Circuit
    {
        public const int ClocksPerSample = 64;
        public const int ClocksPerStep   = 4;
        public const int StepsPerSample  = ClocksPerSample / ClocksPerStep;

        private const double ClockHz = 640000.0;
        private const double StepSeconds = ClocksPerStep / ClockHz;

        private const double Vcc = 5.0;
        private const double R = 15e3;    // R12, R11, R8, R14.
        private const double C8 = 6.8e-9, C9 = 1.5e-9, C10 = 3.3e-9, C7 = 100e-9;

        // Voltage of the first node, from Thevenin : nothing, DA0 low (Q1 saturated), DA1 low.
        private static readonly double NodeIdle = Vcc / 2;
        private static readonly double NodeUp   = (Vcc / 560 + (Vcc - 0.1) / 1000) / (2 / 560.0 + 1 / 1000.0);
        private static readonly double NodeDown = (Vcc / 560 + 0.9 / 390) / (2 / 560.0 + 1 / 390.0);

        // Q4.
        private const double Beta = 500, BetaR = 4, ThermalV = 0.02585, SaturationI = 2e-14;
        private const double RFeedback = 270e3, RCollector = 1000, RSupply = 100;
        private const double RLoad = 1200 + 470; // Mixing resistors, R16 and R17.

        private const double TableMin = -3.0, TableMax = 4.0;
        private const int    TableSize = 7 * 512;
        private static readonly float[] tableCollector = new float[TableSize + 1];
        private static readonly float[] tableCurrent   = new float[TableSize + 1]; // Through R14, in volts per step across C7.
        private static readonly double restInput;

        public static readonly double RestVoltage;

        // Voltage at the inputs of the filter, 2 capacitors of the first stage and the one of the second.
        private static readonly double[,] ad = new double[3, 3];
        private static readonly double[]  bd = new double[3];

        private double va, vb, vc, vc7;

        public double Output { get; private set; } // Volts at the collector of Q4, without the voltage at rest.

        static M50805Circuit()
        {
            // d(va), d(vb), d(vc) = a * (va, vb, vc) + b * input. The transistors Q2 and Q3 only follow, the 0.6V of their bases
            // are constant so they are left out.
            var a = new double[3, 3];
            a[1, 0] =  1 / (R * C9);
            a[1, 1] = -1 / (R * C9);
            a[0, 0] = a[1, 0] - 2 / (R * C8);
            a[0, 1] = a[1, 1] + 1 / (R * C8);
            a[2, 1] =  1 / (R * C10);
            a[2, 2] = -1 / (R * C10);

            // Exact solution for a constant input : ad = exp(a * t), bd = (integral of exp(a * t)) * b.
            var term = new double[3, 3];
            var sum  = new double[3, 3];
            for (int i = 0; i < 3; i++)
                term[i, i] = 1.0;

            for (int n = 1; n < 30; n++)
            {
                for (int i = 0; i < 3; i++)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        ad[i, j]  += term[i, j];
                        sum[i, j] += term[i, j] * StepSeconds / n;
                    }
                }

                var next = new double[3, 3];
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        for (int k = 0; k < 3; k++)
                            next[i, j] += term[i, k] * a[k, j] * StepSeconds / n;
                term = next;
            }

            for (int i = 0; i < 3; i++)
                bd[i] = sum[i, 0] / (R * C8);

            // At rest no current goes through C7, which gives the voltage of the supply (after its 100 ohm resistor) and
            // the one that the coupling capacitors of the console take.
            var supply = Vcc;
            var load = 3.0;
            var vbe = 0.65;
            var vce = 3.0;

            for (int i = 0; i < 200; i++)
            {
                SolveAmp(null, supply, load, ref vbe, ref vce);
                supply += 0.5 * (Vcc - (supply - vce) * RSupply / RCollector - supply);
                load   += 0.5 * (vce - load);
            }

            RestVoltage = vce;
            restInput = vbe;

            for (int i = 0; i <= TableSize; i++)
            {
                var input = TableMin + (TableMax - TableMin) * i / TableSize;
                SolveAmp(input, supply, load, ref vbe, ref vce);
                tableCollector[i] = (float)(vce - RestVoltage);
                tableCurrent[i]   = (float)((input - vbe) / R / C7 * StepSeconds);
            }
        }

        // Voltages of the base and the collector of Q4 for an input before R14, null for no current.
        private static void SolveAmp(double? input, double supply, double load, ref double vbe, ref double vce)
        {
            for (int i = 0; i < 100; i++)
            {
                var ef = Math.Exp(Math.Min(vbe, 0.85) / ThermalV);
                var er = Math.Exp(Math.Min(vbe - vce, 0.85) / ThermalV);
                var ibc = SaturationI * (er - 1) / BetaR;
                var ic = SaturationI * (ef - er) - ibc;
                var ib = SaturationI * (ef - 1) / Beta + ibc;
                var gf = SaturationI * ef / ThermalV;
                var gr = SaturationI * er / ThermalV;

                // Currents going in each node, 0 when solved, and how they change with the 2 voltages.
                var f1 = (input.HasValue ? (input.Value - vbe) / R : 0.0) + (vce - vbe) / RFeedback - ib;
                var f2 = (supply - vce) / RCollector + (load - vce) / RLoad + (vbe - vce) / RFeedback - ic;
                var j11 = (input.HasValue ? -1 / R : 0.0) - 1 / RFeedback - gf / Beta - gr / BetaR;
                var j12 = 1 / RFeedback + gr / BetaR;
                var j21 = 1 / RFeedback - gf + gr + gr / BetaR;
                var j22 = -1 / RCollector - 1 / RLoad - 1 / RFeedback - gr - gr / BetaR;

                var det = j11 * j22 - j12 * j21;
                var d1 = (-f1 * j22 + f2 * j12) / det;
                var d2 = (-f2 * j11 + f1 * j21) / det;

                vbe += Utils.Clamp(d1, -0.05, 0.05);
                vce += Utils.Clamp(d2, -0.25, 0.25);

                if (Math.Abs(d1) < 1e-9 && Math.Abs(d2) < 1e-9)
                    break;
            }
        }

        public M50805Circuit()
        {
            Reset();
        }

        // As if it had been on, and silent, for a long time.
        public void Reset()
        {
            va = vb = vc = NodeIdle;
            vc7 = NodeIdle - restInput;
            Output = 0.0;
        }

        // True when nothing can be heard anymore.
        public bool IsAtRest => Math.Abs(Output) < 2e-4 && Math.Abs(vc - NodeIdle) < 2e-4 && Math.Abs(vc - vc7 - restInput) < 2e-4;

        // Runs 4 clocks of the chip (1/16 of a sample). "value" is the current sample of the chip (-63 to 63).
        public void Step(int value, int step)
        {
            // Part of these 4 clocks where the pin is low.
            var low = Utils.Clamp(Math.Abs(value) - step * ClocksPerStep, 0, ClocksPerStep) / (double)ClocksPerStep;
            var u = NodeIdle + low * ((value > 0 ? NodeUp : NodeDown) - NodeIdle);

            var a = ad[0, 0] * va + ad[0, 1] * vb + ad[0, 2] * vc + bd[0] * u;
            var b = ad[1, 0] * va + ad[1, 1] * vb + ad[1, 2] * vc + bd[1] * u;
            var c = ad[2, 0] * va + ad[2, 1] * vb + ad[2, 2] * vc + bd[2] * u;
            va = a;
            vb = b;
            vc = c;

            var pos = Utils.Clamp((vc - vc7 - TableMin) * (TableSize / (TableMax - TableMin)), 0.0, TableSize - 1e-6);
            var idx = (int)pos;
            var frac = pos - idx;

            Output = tableCollector[idx] + (tableCollector[idx + 1] - tableCollector[idx]) * frac;
            vc7 += tableCurrent[idx] + (tableCurrent[idx + 1] - tableCurrent[idx]) * frac;
        }
    }
}
