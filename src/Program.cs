namespace Trysac.UnityAssetAuditor;

/// <summary>Entry point of the <c>unity-asset-auditor</c> command.</summary>
public static class Program
{
    /// <summary>Runs the command on the process arguments.</summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The process exit code: 0, 1 or 2.</returns>
    public static int Main(string[] args)
    {
        return AssetAuditorCli.Run(args, Console.Out, Console.Error);
    }
}
