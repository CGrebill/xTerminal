namespace Fixture.Broken;

public static class TypeError
{
    public static int Run()
    {
        int count = "not a number";
        return count;
    }
}
