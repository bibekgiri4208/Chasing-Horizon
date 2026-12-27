namespace RB26DETT
{
    // One instance per profile per bench. Geometry stays fixed while the UI
    // adjusts the independent mix targets, even across live profile switches.
    internal sealed class EngineProfile
    {
        public readonly string Name, Description, Timing;
        public readonly int Idle, Redline;
        public readonly float Litres, SecondsPerFiringAtOneRpm;
        public readonly bool TwinTurbo;
        public readonly int[] Order;
        public readonly float[] Primaries, Balance;
        public volatile float Exhaust, Intake, Combustion, Turbo, Separation, Mechanical;
        public volatile float Length, Reflection, PlenumHz, Edge, Variation;

        public static EngineProfile InlineSix() => new EngineProfile(
            "RB26DETT", "2.6 L  /  INLINE SIX  /  TWIN TURBO", 900, 8000, 2.568f, true,
            new[] { 1, 5, 3, 6, 2, 4 },
            new[] { 0.39f, 0.30f, 0.35f, 0.34f, 0.29f, 0.42f },
            new[] { 1.01f, 0.98f, 1.025f, 1f, 0.99f, 0.97f });

        public static EngineProfile CrossPlaneV8() => new EngineProfile(
            "6.2 L V8", "CROSS-PLANE V8  /  NATURALLY ASPIRATED", 750, 6600, 6.162f, false,
            new[] { 1, 8, 7, 2, 6, 5, 4, 3 },
            new[] { 0.82f, 0.71f, 0.63f, 0.59f, 0.54f, 0.68f, 0.76f, 0.85f },
            new[] { 1.04f, 0.96f, 1.02f, 0.95f, 1.03f, 0.98f, 1f, 1.02f });

        private EngineProfile(string name, string description, int idle, int redline, float litres,
            bool turbo, int[] order, float[] primaries, float[] balance)
        {
            Name = name;
            Description = description;
            Idle = idle;
            Redline = redline;
            Litres = litres;
            TwinTurbo = turbo;
            Timing = string.Join("-", order) + "    /    " + (720 / order.Length) + "°    /    " + redline + " RPM";
            SecondsPerFiringAtOneRpm = 120f / order.Length;
            Order = order;
            for (int i = 0; i < order.Length; i++) Order[i]--; // zero-based DSP indices
            Primaries = primaries;
            Balance = balance;
            Reset();
        }

        public void Reset()
        {
            Exhaust = TwinTurbo ? 0.90f : 0.84f;
            Intake = TwinTurbo ? 0.72f : 0.66f;
            Combustion = TwinTurbo ? 0.65f : 0.58f;
            Turbo = 0.65f;
            Separation = 0.62f;
            Mechanical = TwinTurbo ? 0.42f : 0.50f;
            Length = TwinTurbo ? 2.65f : 3.24f;
            Reflection = TwinTurbo ? 0.48f : 0.57f;
            PlenumHz = TwinTurbo ? 335f : 215f;
            Edge = TwinTurbo ? 0.60f : 0.51f;
            Variation = TwinTurbo ? 0.45f : 0.72f;
        }
    }
}
