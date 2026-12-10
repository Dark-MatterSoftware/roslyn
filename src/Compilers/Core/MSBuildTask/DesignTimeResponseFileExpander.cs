// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Roslyn.Utilities;

namespace Microsoft.CodeAnalysis.BuildTasks
{
    /// <summary>
    /// Expands response file ('@file') arguments in the design-time CommandLineArgs output of the compiler tasks,
    /// in place and with the compilers' own rules, so a design-time consumer that discards '@' arguments still
    /// receives the options the compiler would read from those files.
    /// </summary>
    /// <remarks>
    /// <para>The compilers (csc and vbc) expand '@' arguments in place at any position and recursively: a line is
    /// split with <see cref="CommandLineUtilities.SplitResponseFileIntoArguments"/>, '#' comments are removed,
    /// a /noconfig inside a response file is ignored (with warning), and relative paths resolve against the base
    /// directory, which is the project directory. This type uses the same shared helpers.</para>
    /// <para>When a top-level argument cannot be expanded faithfully (a path that does not resolve, a file that cannot
    /// be read, a response file that includes itself, or nesting too deep for the stack), the original argument is kept
    /// unchanged, as without expansion, and a message is logged. The compiler would report an error, or overflow the
    /// stack for a cycle; a design-time build must not fail or change meaning silently.</para>
    /// </remarks>
    internal sealed class DesignTimeResponseFileExpander
    {
        internal const string PathNotResolvedMessage = "DesignTimeResponseFileExpansion_PathNotResolved";
        internal const string CycleMessage = "DesignTimeResponseFileExpansion_Cycle";
        internal const string UnreadableMessage = "DesignTimeResponseFileExpansion_Unreadable";
        internal const string TooDeepMessage = "DesignTimeResponseFileExpansion_TooDeep";

        private static readonly char s_directorySeparator = Path.DirectorySeparatorChar;

        private readonly string _baseDirectory;
        private readonly Func<string, TextReader> _openFile;
        private readonly Action<string, object[]> _logMessage;
        private readonly StringComparer _pathComparer = PlatformInformation.IsUnix ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        private readonly List<string> _activeFiles = new List<string>();
        private readonly StringBuilder _builder = new StringBuilder();

        /// <param name="baseDirectory">The absolute directory relative response file paths resolve against.</param>
        /// <param name="openFile">Opens a response file by its absolute path, as the compiler does.</param>
        /// <param name="logMessage">Logs a message from the task resources: the resource name and its arguments.</param>
        internal DesignTimeResponseFileExpander(string baseDirectory, Func<string, TextReader> openFile, Action<string, object[]> logMessage)
        {
            _baseDirectory = baseDirectory;
            _openFile = openFile;
            _logMessage = logMessage;
        }

        /// <summary>
        /// Opens a response file with the settings of CommandLineParser.CreateTextFileReader: shared read access,
        /// with the encoding from a byte order mark when present and UTF-8 otherwise.
        /// </summary>
        internal static TextReader OpenResponseFile(string fullPath)
        {
#pragma warning disable RS0030 // The path is absolute (resolved against the project directory), as for the compiler.
            return new StreamReader(
                new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read),
                detectEncodingFromByteOrderMarks: true);
#pragma warning restore RS0030
        }

        internal List<string> Expand(List<string> arguments)
        {
            var result = new List<string>(arguments.Count);
            foreach (var argument in arguments)
            {
                // The compiler trims the end of each argument before it looks for '@'.
                if (!argument.TrimEnd().StartsWith("@", StringComparison.Ordinal))
                {
                    result.Add(argument);
                    continue;
                }

                var expanded = new List<string>();
                _activeFiles.Clear();
                if (TryExpand(argument, argument, expanded))
                {
                    result.AddRange(expanded);
                }
                else
                {
                    result.Add(argument);
                }
            }

            return result;
        }

        private bool TryExpand(string topLevelArgument, string argument, List<string> output)
        {
            // CommandLineParser.FlattenArgs: path = RemoveQuotesAndSlashes(arg.Substring(1)).TrimEnd(null).
            var trimmed = argument.TrimEnd();
            var path = CommandLineUtilities.RemoveQuotesAndSlashes(trimmed.Substring(1), _builder).TrimEnd(null);
            var resolvedPath = ResolvePath(path, _baseDirectory);
            string? normalizedPath = resolvedPath is null ? null : TryNormalize(resolvedPath);
            if (resolvedPath is null || normalizedPath is null)
            {
                _logMessage(PathNotResolvedMessage, new object[] { topLevelArgument, path });
                return false;
            }

            foreach (var active in _activeFiles)
            {
                if (_pathComparer.Equals(active, normalizedPath))
                {
                    _logMessage(CycleMessage, new object[] { topLevelArgument, resolvedPath });
                    return false;
                }
            }

            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
            }
            catch (InsufficientExecutionStackException)
            {
                _logMessage(TooDeepMessage, new object[] { topLevelArgument });
                return false;
            }

            var fileArguments = new List<string>();
            try
            {
                using var reader = _openFile(resolvedPath);
                CommandLineUtilities.SplitResponseFileIntoArguments(reader, new StringBuilder(), fileArguments);
            }
            catch (Exception e)
            {
                _logMessage(UnreadableMessage, new object[] { topLevelArgument, resolvedPath, e.Message });
                return false;
            }

            _activeFiles.Add(normalizedPath);
            try
            {
                foreach (var fileArgument in fileArguments)
                {
                    // The compiler ignores /noconfig in a response file; only a top-level /noconfig takes effect.
                    if (CommandLineUtilities.IsNoConfigOption(fileArgument))
                    {
                        continue;
                    }

                    var nested = fileArgument.TrimEnd();
                    if (nested.StartsWith("@", StringComparison.Ordinal))
                    {
                        if (!TryExpand(topLevelArgument, nested, output))
                        {
                            return false;
                        }
                    }
                    else
                    {
                        output.Add(nested);
                    }
                }
            }
            finally
            {
                _activeFiles.RemoveAt(_activeFiles.Count - 1);
            }

            return true;
        }

        private static string? TryNormalize(string path)
        {
            try
            {
#pragma warning disable RS0030 // The path is already absolute; this call only canonicalizes it for comparison.
                return Path.GetFullPath(path);
#pragma warning restore RS0030
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// FileUtilities.ResolveRelativePath(path, baseDirectory) as the compiler calls it for '@' arguments, by
        /// PathUtilities.GetPathKind. Returns null where the compiler does not resolve the path, and where it resolves a
        /// root-relative path against a base directory that is not rooted at a drive.
        /// </summary>
        internal static string? ResolvePath(string path, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                // PathKind.Empty
                return null;
            }

            if (IsAbsolute(path))
            {
                return path;
            }

            if (path[0] == '.')
            {
                if (path.Length == 1)
                {
                    // "."
                    return baseDirectory;
                }

                if (IsDirectorySeparator(path[1]) || (path[1] == '.' && (path.Length == 2 || IsDirectorySeparator(path[2]))))
                {
                    // ".\x", "..", "..\x"
                    return CombinePathsUnchecked(baseDirectory, path);
                }
            }

            if (!PlatformInformation.IsUnix)
            {
                if (IsDirectorySeparator(path[0]))
                {
                    // PathKind.RelativeToCurrentRoot: "\x" resolves against the root of the base directory.
                    if (baseDirectory.Length >= 3 && baseDirectory[1] == ':' && IsDirectorySeparator(baseDirectory[2]))
                    {
                        return CombinePathsUnchecked(baseDirectory.Substring(0, 3), path.Substring(1));
                    }

                    return null;
                }

                if (path.Length >= 2 && path[1] == ':' && (path.Length <= 2 || !IsDirectorySeparator(path[2])))
                {
                    // PathKind.RelativeToDriveDirectory ("C:x"): the compiler does not resolve it either.
                    return null;
                }
            }

            // PathKind.Relative
            return CombinePathsUnchecked(baseDirectory, path);
        }

        private static bool IsDirectorySeparator(char c) => c == s_directorySeparator || c == '/';

        private static bool IsAbsolute(string path)
        {
            if (PlatformInformation.IsUnix)
            {
                return path[0] == '/';
            }

            // "C:\" or "\\machine\share"
            return (path.Length >= 3 && path[1] == ':' && IsDirectorySeparator(path[2]))
                || (path.Length >= 2 && IsDirectorySeparator(path[0]) && IsDirectorySeparator(path[1]));
        }

        private static string CombinePathsUnchecked(string root, string relativePath)
        {
            char c = root[root.Length - 1];
            if (!IsDirectorySeparator(c) && c != ':')
            {
                return root + s_directorySeparator + relativePath;
            }

            return root + relativePath;
        }
    }
}
