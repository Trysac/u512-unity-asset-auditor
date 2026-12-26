/// <summary>
/// .NET startup hook used by the process test. When the test assembly is started as a separate
/// process with this hook and the enabling variable, it runs the real command entry point instead
/// of the test host and exits with its code.
/// </summary>
internal static class StartupHook
{
    internal const string EnabledVariable = "UNITY_ASSET_AUDITOR_CLI_HOOK";

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable(EnabledVariable) != "1")
        {
            return;
        }
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        Environment.Exit(Trysac.UnityAssetAuditor.Program.Main(args));
    }
}
