namespace Trysac.UnityAssetAuditor.Command;

/// <summary>Entry point of the <c>unity-asset-auditor</c> command.</summary>
internal static class Program
{
    /// <summary>Runs the command.</summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The process exit code.</returns>
    private static int Main(string[] args)
    {
        // A redirected Windows console would otherwise use its own code page and break the JSON output.
        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        return AssetAuditorCli.Run(args, Console.Out, Console.Error);
    }
}
