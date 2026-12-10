namespace Fixture.Warns;

public static class Unused
{
    public static string Run()
    {
        int unused = 42;
        return Fixture.Lib.Greeting.For("warnings");
    }
}
