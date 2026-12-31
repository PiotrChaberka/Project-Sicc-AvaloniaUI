namespace Project_SICC;

// One version source: the Version property in the project file.
public static class AppVersion
{
    public static string Display => $"v{typeof(AppVersion).Assembly.GetName().Version!.ToString(3)}";
}