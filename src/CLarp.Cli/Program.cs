using System.Text;
using CLarp.Studio;

namespace CLarp.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        ConfigureConsole();

        if (args.Length == 0)
        {
            return new StudioTerminal().Run();
        }

        bool inheritProgramConsole =
            !Console.IsInputRedirected
            && !Console.IsOutputRedirected
            && !Console.IsErrorRedirected;
        CommandResult result = CommandRouter.Execute(
            args,
            inheritProgramConsole);

        if (result.StandardOutput.Length > 0)
        {
            if (result.WriteStreamsVerbatim)
            {
                Console.Out.Write(result.StandardOutput);
            }
            else
            {
                Console.Out.WriteLine(result.StandardOutput);
            }
        }

        if (result.StandardError.Length > 0)
        {
            if (result.WriteStreamsVerbatim)
            {
                Console.Error.Write(result.StandardError);
            }
            else
            {
                Console.Error.WriteLine(result.StandardError);
            }
        }

        return result.ExitCode;
    }

    private static void ConfigureConsole()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;
    }
}
