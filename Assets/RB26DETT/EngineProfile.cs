namespace RB26DETT
{
    internal enum Induction { Natural, TwinTurbo, TwinScrew, TwinScroll }

    // One instance per profile per bench. Geometry stays fixed while the UI
    // adjusts the independent mix targets, even across live profile switches.
    internal sealed class EngineProfile
    {
        public readonly string Name, Description, Timing;
        public readonly int Idle, Redline;
        public readonly float Litres, SecondsPerFiringAtOneRpm;
        private readonly Induction induction;
        public bool TwinTurbo => induction == Induction.TwinTurbo;
        public bool TwinScroll => induction == Induction.TwinScroll;
        public bool Turbocharged => TwinTurbo || TwinScroll;
        public bool Supercharged => induction == Induction.TwinScrew;
        public bool Boosted => induction != Induction.Natural;
        public bool QuadThrottles => Order.Length == 4 && !Boosted;
        public bool IsFlatSix => Order.Length == 6 && !Boosted;
        public bool IsV8 => Order.Length == 8;
        public bool IsV10 => Order.Length == 10;
        // In units of the mean firing interval. On the common-pin V10
        // each pair fires 90° apart, then 54° to the next pair (mean 72°).
        public float GapBefore(int index) => IsV10 ? ((index & 1) == 0 ? 0.75f : 1.25f) : 1f;
        public readonly int[] Order;
        public readonly float[] Primaries, Balance;
        public volatile float Exhaust, Intake, Combustion, Charger, Separation, Stacks, Mechanical;
        public volatile bool ReleaseFx;
        public volatile float Length, Reflection, PlenumHz, Edge, Variation;
        public string ChannelName => QuadThrottles ? "ITB stacks" :
            Supercharged ? "Supercharger" : Turbocharged ? "Turbo" : "Bank separation";
        public float ChannelLevel
        {
            get => QuadThrottles ? Stacks : Boosted ? Charger : Separation;
            set
            {
                if (QuadThrottles) Stacks = value;
                else if (Boosted) Charger = value;
                else Separation = value;
            }
        }

        public static EngineProfile InlineSix() => new EngineProfile(
            "RB26DETT", "2.6 L  /  INLINE SIX  /  TWIN TURBO", 900, 8000, 2.568f, Induction.TwinTurbo,
            new[] { 1, 5, 3, 6, 2, 4 },
            new[] { 0.39f, 0.30f, 0.35f, 0.34f, 0.29f, 0.42f },
            new[] { 1.01f, 0.98f, 1.025f, 1f, 0.99f, 0.97f });

        // Cylinders 1-3 and 4-6 each feed their own three-into-one header.
        public static EngineProfile FlatSix() => new EngineProfile(
            "911 GT3", "4.0 L  /  FLAT SIX  /  NATURALLY ASPIRATED", 900, 9000, 3.996f, Induction.Natural,
            new[] { 1, 6, 2, 4, 3, 5 },
            new[] { 0.52f, 0.48f, 0.50f, 0.51f, 0.49f, 0.53f },
            new[] { 1.018f, 0.987f, 1.006f, 0.981f, 1.015f, 0.993f });

        public static EngineProfile InlineFour() => new EngineProfile(
            "4G63T", "2.0 L  /  INLINE FOUR  /  TWIN-SCROLL TURBO", 800, 7500, 1.997f, Induction.TwinScroll,
            new[] { 1, 3, 4, 2 },
            new[] { 0.34f, 0.24f, 0.27f, 0.37f },
            new[] { 1.025f, 0.98f, 1.01f, 0.985f });

        public static EngineProfile Blacktop() => new EngineProfile(
            "4A-GE", "1.6 L  /  20V BLACKTOP  /  QUAD ITBs", 850, 8200, 1.587f, Induction.Natural,
            new[] { 1, 3, 4, 2 },
            new[] { 0.49f, 0.47f, 0.45f, 0.50f },
            new[] { 1.012f, 0.984f, 1.018f, 0.986f });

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

        public static EngineProfile CommonPinV10() => new EngineProfile(
            "5.2 L V10", "5.2 L V10  /  NATURALLY ASPIRATED", 850, 8700, 5.204f, Induction.Natural,
            new[] { 1, 6, 5, 10, 2, 7, 3, 8, 4, 9 },
            new[] { 0.49f, 0.46f, 0.43f, 0.45f, 0.48f, 0.47f, 0.45f, 0.44f, 0.48f, 0.50f },
            new[] { 1.01f, 0.98f, 1.02f, 0.99f, 1f, 0.985f, 1.015f, 1.01f, 0.975f, 1.015f });

        private EngineProfile(string name, string description, int idle, int redline, float litres,
            Induction induction, int[] order, float[] primaries, float[] balance)
        {
            Name = name;
            Description = description;
            Idle = idle;
            Redline = redline;
            Litres = litres;
            this.induction = induction;
            Order = order;
            string spacing = IsV10 ? "54° / 90°" : (720 / order.Length) + "°";
            Timing = string.Join("-", order) + "    /    " + spacing + "    /    " + redline + " RPM";
            SecondsPerFiringAtOneRpm = 120f / order.Length;
            for (int i = 0; i < order.Length; i++) Order[i]--; // zero-based DSP indices
            Primaries = primaries;
            Balance = balance;
            Reset();
        }

        public void Reset()
        {
            ReleaseFx = Turbocharged;
            if (IsFlatSix)
            {
                Exhaust = 0.83f;
                Intake = 0.78f;
                Combustion = 0.56f;
                Separation = 0.62f;
                Mechanical = 0.54f;
                Length = 1.87f;
                Reflection = 0.31f;
                PlenumHz = 348f;
                Edge = 0.79f;
                Variation = 0.41f;
                return;
            }
            if (QuadThrottles)
            {
                Exhaust = 0.81f;
                Intake = 0.68f;
                Combustion = 0.60f;
                Stacks = 0.82f;
                Mechanical = 0.48f;
                Length = 2.53f;
                Reflection = 0.28f;
                PlenumHz = 385f;
                Edge = 0.75f;
                Variation = 0.48f;
                return;
            }
            if (TwinScroll)
            {
                Exhaust = 0.87f;
                Intake = 0.68f;
                Combustion = 0.64f;
                Charger = 0.72f;
                Separation = 0f;
                Mechanical = 0.46f;
                Length = 2.84f;
                Reflection = 0.26f;
                PlenumHz = 294f;
                Edge = 0.72f;
                Variation = 0.54f;
                return;
            }
            if (IsV10)
            {
                Exhaust = 0.84f;
                Intake = 0.76f;
                Combustion = 0.52f;
                Charger = 0f;
                Separation = 0.58f;
                Mechanical = 0.39f;
                Length = 1.96f;
                Reflection = 0.36f;
                PlenumHz = 405f;
                Edge = 0.78f;
                Variation = 0.36f;
                return;
            }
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
