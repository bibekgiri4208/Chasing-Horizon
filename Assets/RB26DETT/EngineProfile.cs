namespace RB26DETT
{
    internal enum Induction { Natural, TwinTurbo, TwinScrew }

    // One instance per profile per bench. Geometry stays fixed while the UI
    // adjusts the independent mix targets, even across live profile switches.
    internal sealed class EngineProfile
    {
        public readonly string Name, Description, Timing;
        public readonly int Idle, Redline;
        public readonly float Litres, SecondsPerFiringAtOneRpm;
        private readonly Induction induction;
        public bool TwinTurbo => induction == Induction.TwinTurbo;
        public bool Supercharged => induction == Induction.TwinScrew;
        public bool Boosted => induction != Induction.Natural;
        public bool IsV8 => Order.Length == 8;
        public readonly int[] Order;
        public readonly float[] Primaries, Balance;
        public volatile float Exhaust, Intake, Combustion, Charger, Separation, Mechanical;
        public volatile bool ReleaseFx;
        public volatile float Length, Reflection, PlenumHz, Edge, Variation;
        public string ChannelName => Supercharged ? "Supercharger" : TwinTurbo ? "Turbo" : "Bank separation";
        public float ChannelLevel
        {
            get => Boosted ? Charger : Separation;
            set
            {
                if (Boosted) Charger = value;
                else Separation = value;
            }
        }

        public static EngineProfile InlineSix() => new EngineProfile(
            "RB26DETT", "2.6 L  /  INLINE SIX  /  TWIN TURBO", 900, 8000, 2.568f, Induction.TwinTurbo,
            new[] { 1, 5, 3, 6, 2, 4 },
            new[] { 0.39f, 0.30f, 0.35f, 0.34f, 0.29f, 0.42f },
            new[] { 1.01f, 0.98f, 1.025f, 1f, 0.99f, 0.97f });

        public static EngineProfile CrossPlaneV8() => new EngineProfile(
            "6.2 L V8", "CROSS-PLANE V8  /  NATURALLY ASPIRATED", 750, 6600, 6.162f, Induction.Natural,
            new[] { 1, 8, 7, 2, 6, 5, 4, 3 },
            new[] { 0.82f, 0.71f, 0.63f, 0.59f, 0.54f, 0.68f, 0.76f, 0.85f },
            new[] { 1.04f, 0.96f, 1.02f, 0.95f, 1.03f, 0.98f, 1f, 1.02f });

        public static EngineProfile SuperchargedHemi() => new EngineProfile(
            "HEMI V8", "SRT HELLCAT  /  6.2 L SUPERCHARGED V8", 725, 6200, 6.166f, Induction.TwinScrew,
            new[] { 1, 8, 4, 3, 6, 5, 7, 2 },
            new[] { 0.61f, 0.57f, 0.49f, 0.43f, 0.40f, 0.46f, 0.53f, 0.64f },
            new[] { 1.025f, 0.985f, 1.01f, 0.96f, 1.04f, 0.975f, 1.015f, 0.99f });

        private EngineProfile(string name, string description, int idle, int redline, float litres,
            Induction induction, int[] order, float[] primaries, float[] balance)
        {
            Name = name;
            Description = description;
            Idle = idle;
            Redline = redline;
            Litres = litres;
            this.induction = induction;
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
            ReleaseFx = TwinTurbo;
            if (Supercharged)
            {
                Exhaust = 0.86f;
                Intake = 0.52f;
                Combustion = 0.62f;
                Charger = 0.82f;
                Separation = 0.64f;
                Mechanical = 0.46f;
                Length = 3.31f;
                Reflection = 0.43f;
                PlenumHz = 228f;
                Edge = 0.73f;
                Variation = 0.66f;
                return;
            }
            Exhaust = TwinTurbo ? 0.90f : 0.84f;
            Intake = TwinTurbo ? 0.72f : 0.66f;
            Combustion = TwinTurbo ? 0.65f : 0.58f;
            Charger = 0.65f;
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
