namespace FarFutureWeaponry.Core
{
    /// <summary>The short guide in FFW's window in the editor: how to build a superlaser, and a bomb. Its parts are called what the
    /// part list calls them (the tests check that, and that what it says to stack works).</summary>
    public sealed class BuildGuide
    {
        /// <summary>One part in the drawing: which step it's in, and what the beam's like coming out of its top (0: none, 1: plain, 2: a crystal's).</summary>
        public struct Block { public string Text; public int Step, Beam; public BeamPartKind Kind; }

        public string Name; public string[] Steps;
        public Block[] Stack;            // (top to bottom, as it's built)
        public string Side; public int SideStep;       // beside the generator, on a conduit

        static Block B(string text, int step, int beam, BeamPartKind kind) => new Block { Text = text, Step = step, Beam = beam, Kind = kind };

        public static readonly BuildGuide Superlaser_ = new BuildGuide
        {
            Name = "Superlaser",
            Steps = new[]
            {
                "Stack 4 Primary Focusing Coils on top of a Tributary Beam Generator.",
                "Add an Amplification Chamber, and put an Amplification Crystal on the node inside it.",
                "Add a Resonance Alignment Lens, then a Tributary Targeting Array.",
                "Join a Beam Capacitor Bank to the generator's side with a Beam Power Conduit. Add Gravitational Flux Dampeners till Dampening isn't red.",
                "Put one or more of these around a Focusing Dish, facing the same way, with their arrays about level with its rim.",
                "To fire: aim the ship, open the dish's Firing console, switch the beams on, and press FIRE once it lights.",
            },
            Stack = new[]
            {
                B("Focusing Dish", 5, 0, BeamPartKind.Lens), B("Tributary Targeting Array", 3, 2, BeamPartKind.TributaryArray), B("Alignment Lens", 3, 2, BeamPartKind.AlignLens),
                B("Chamber + Crystal", 2, 2, BeamPartKind.Chamber), B("Focusing Coil ×4", 1, 1, BeamPartKind.FocusCoil), B("Beam Generator", 1, 1, BeamPartKind.Generator),
            },
            Side = "Capacitor Bank", SideStep = 4,
        };

        public static readonly BuildGuide Bomb = new BuildGuide
        {
            Name = "Bomb",
            Steps = new[]
            {
                "Stack 4 Primary Focusing Coils on top of a Tributary Beam Generator.",
                "Add an Amplification Chamber, and put an Amplification Crystal on the node inside it.",
                "Add a Beam Accumulator, base down.",
                "Join a Beam Capacitor Bank to the generator's side with a Beam Power Conduit. Add Gravitational Flux Dampeners till Dampening isn't red.",
                "Hold a Beam Reflector over the accumulator, its mirror facing straight down at it.",
                "To fill it: the generator's Fire beam button. Firing again adds more. To set it off: the accumulator's Fire beam button.",
            },
            Stack = new[]
            {
                B("Beam Reflector", 5, 0, BeamPartKind.Reflector), B("Beam Accumulator", 3, 2, BeamPartKind.Accumulator), B("Chamber + Crystal", 2, 2, BeamPartKind.Chamber),
                B("Focusing Coil ×4", 1, 1, BeamPartKind.FocusCoil), B("Beam Generator", 1, 1, BeamPartKind.Generator),
            },
            Side = "Capacitor Bank", SideStep = 4,
        };

        public static readonly BuildGuide[] All = { Superlaser_, Bomb };
    }
}
