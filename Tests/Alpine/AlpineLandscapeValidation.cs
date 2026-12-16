// Backward-compatible entry point. Validation now runs in actual Play Mode and
// checks rendered terrain as well as collision, water motion and seeded driving.
public static class AlpineLandscapeValidation
{
    public static void Run() => AlpineTougeValidation.Begin();
}
