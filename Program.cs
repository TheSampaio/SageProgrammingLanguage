using Sage.Core;
using Sage.Graphify;
using Sage.Utilities;

namespace Sage
{
    /// <summary>
    /// Entry point for the Sage Compiler CLI.
    /// </summary>
    internal static class Program
    {
        /// <summary>Usage text printed by <c>sage --help</c>; keep in sync with <c>docs/cli.md</c>.</summary>
        private static string HelpText => $$"""
            Sage Compiler v{{SageInfo.FullVersion}}

            Usage:
              sage new <name>              Create a project with src/main.sg
              sage build                   Compile src/main.sg of the current project to bin/
              sage run                     Build, then run the application (returns its exit status)
              sage <file.sg>               Build and run one source file
              sage check [file.sg]         Analyze and generate C without invoking the native toolchain
              sage graphify <subcommand>   Build or query the semantic index (see docs/graphify.md)
              sage --version | -v          Print the compiler version
              sage --help | -h             Print this help

            Options:
              --diagnostics human|json     Diagnostic format (default: human); json prints one object per line
              --clean                      Discard cached native objects and rebuild everything
              --verbose                    Print pipeline progress and the module graph

            Exit status: 0 on success, 1 on any compilation or tool failure;
            'run' and 'sage <file.sg>' return the application's own exit status.
            """;

        /// <summary>
        /// Primary execution loop for the compiler tool.
        /// </summary>
        private static int Main(string[] args)
        {
            ConsoleHelper.EnableAnsiSupport();

            try
            {
                args = DiagnosticOutput.ConfigureFromArgs(args);
                if (args.Length > 0 && args[0].Equals("graphify", StringComparison.OrdinalIgnoreCase))
                    return GraphifyCommand.Run(args[1..]);
                if (HandleMetaCommands(args)) return 0;
                return CompilationPipeline.Run(args);
            }
            catch (Exception ex)
            {
                CompilerLogger.LogFatal(ex);
                return 1;
            }
            finally
            {
                // Compiled away unless the compiler is built with SAGE_INSTRUMENTATION.
                CompilerInstrumentation.Report();
            }
        }

        /// <summary>
        /// Processes high-level CLI commands such as versioning and project initialization.
        /// </summary>
        /// <returns>True if a meta-command was handled and the application should exit.</returns>
        private static bool HandleMetaCommands(string[] args)
        {
            if (args.Contains("--help") || args.Contains("-h") ||
                (args.Length > 0 && args[0].Equals("help", StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine(HelpText);
                return true;
            }

            if (args.Contains("--version") || args.Contains("-v"))
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"Sage Compiler v{SageInfo.FullVersion}");
                Console.ResetColor();
                return true;
            }

            if (args.Length >= 2 && args[0].Equals("new", StringComparison.OrdinalIgnoreCase))
            {
                ProjectInitializer.Initialize(args[1]);
                return true;
            }

            return false;
        }
    }
}
