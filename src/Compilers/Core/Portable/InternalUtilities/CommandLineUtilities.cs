// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Roslyn.Utilities
{
    internal static class CommandLineUtilities
    {
        /// <summary>
        /// Split a command line by the same rules as Main would get the commands except the original
        /// state of backslashes and quotes are preserved.  For example in normal Windows command line 
        /// parsing the following command lines would produce equivalent Main arguments:
        /// 
        ///     - /r:a,b
        ///     - /r:"a,b"
        /// 
        /// This method will differ as the latter will have the quotes preserved.  The only case where 
        /// quotes are removed is when the entire argument is surrounded by quotes without any inner
        /// quotes. 
        /// </summary>
        /// <remarks>
        /// Rules for command line parsing, according to MSDN:
        /// 
        /// Arguments are delimited by white space, which is either a space or a tab.
        ///  
        /// A string surrounded by double quotation marks ("string") is interpreted 
        /// as a single argument, regardless of white space contained within. 
        /// A quoted string can be embedded in an argument.
        ///  
        /// A double quotation mark preceded by a backslash (\") is interpreted as a 
        /// literal double quotation mark character (").
        ///  
        /// Backslashes are interpreted literally, unless they immediately precede a 
        /// double quotation mark.
        ///  
        /// If an even number of backslashes is followed by a double quotation mark, 
        /// one backslash is placed in the argv array for every pair of backslashes, 
        /// and the double quotation mark is interpreted as a string delimiter.
        ///  
        /// If an odd number of backslashes is followed by a double quotation mark, 
        /// one backslash is placed in the argv array for every pair of backslashes, 
        /// and the double quotation mark is "escaped" by the remaining backslash, 
        /// causing a literal double quotation mark (") to be placed in argv.
        /// </remarks>
        public static List<string> SplitCommandLineIntoArguments(string commandLine, bool removeHashComments)
        {
            return SplitCommandLineIntoArguments(commandLine, removeHashComments, out _);
        }

        public static List<string> SplitCommandLineIntoArguments(string commandLine, bool removeHashComments, out char? illegalChar)
        {
            var list = new List<string>();
            SplitCommandLineIntoArguments(commandLine.AsSpan(), removeHashComments, new StringBuilder(), list, out illegalChar);
            return list;
        }

        public static void SplitCommandLineIntoArguments(ReadOnlySpan<char> commandLine, bool removeHashComments, StringBuilder builder, List<string> list, out char? illegalChar)
        {
            var i = 0;

            builder.Length = 0;
            illegalChar = null;
            while (i < commandLine.Length)
            {
                while (i < commandLine.Length && char.IsWhiteSpace(commandLine[i]))
                {
                    i++;
                }

                if (i == commandLine.Length)
                {
                    break;
                }

                if (commandLine[i] == '#' && removeHashComments)
                {
                    break;
                }

                var quoteCount = 0;
                builder.Length = 0;
                while (i < commandLine.Length && (!char.IsWhiteSpace(commandLine[i]) || (quoteCount % 2 != 0)))
                {
                    var current = commandLine[i];
                    switch (current)
                    {
                        case '\\':
                            {
                                var slashCount = 0;
                                do
                                {
                                    builder.Append(commandLine[i]);
                                    i++;
                                    slashCount++;
                                } while (i < commandLine.Length && commandLine[i] == '\\');

                                // Slashes not followed by a quote character can be ignored for now
                                if (i >= commandLine.Length || commandLine[i] != '"')
                                {
                                    break;
                                }

                                // If there is an odd number of slashes then it is escaping the quote
                                // otherwise it is just a quote.
                                if (slashCount % 2 == 0)
                                {
                                    quoteCount++;
                                }

                                builder.Append('"');
                                i++;
                                break;
                            }

                        case '"':
                            builder.Append(current);
                            quoteCount++;
                            i++;
                            break;

                        default:
                            if ((current >= 0x1 && current <= 0x1f) || current == '|')
                            {
                                if (illegalChar == null)
                                {
                                    illegalChar = current;
                                }
                            }
                            else
                            {
                                builder.Append(current);
                            }

                            i++;
                            break;
                    }
                }

                // If the quote string is surrounded by quotes with no interior quotes then 
                // remove the quotes here. 
                if (quoteCount == 2 && builder[0] == '"' && builder[builder.Length - 1] == '"')
                {
                    builder.Remove(0, length: 1);
                    builder.Remove(builder.Length - 1, length: 1);
                }

                if (builder.Length > 0)
                {
                    list.Add(builder.ToString());
                }
            }
        }

        /// <summary>
        /// Splits the contents of a response file into arguments, the way the compilers do: each line (ended by
        /// CR, LF or CR LF) is split with <see cref="SplitCommandLineIntoArguments(ReadOnlySpan{char}, bool, StringBuilder, List{string}, out char?)"/>,
        /// with '#' comments removed. Exceptions from <paramref name="reader"/> propagate to the caller.
        /// </summary>
        public static void SplitResponseFileIntoArguments(TextReader reader, StringBuilder builder, List<string> arguments)
        {
            Span<char> lineBuffer = stackalloc char[256];
            var lineBufferLength = 0;
            while (true)
            {
                var ch = reader.Read();
                if (ch == -1)
                {
                    if (lineBufferLength > 0)
                    {
                        builder.Length = 0;
                        SplitCommandLineIntoArguments(
                            lineBuffer.Slice(0, lineBufferLength),
                            removeHashComments: true,
                            builder,
                            arguments,
                            out _);
                    }
                    break;
                }

                if (ch is '\r' or '\n')
                {
                    if (ch is '\r' && reader.Peek() == '\n')
                    {
                        reader.Read();
                    }

                    builder.Length = 0;
                    SplitCommandLineIntoArguments(
                        lineBuffer.Slice(0, lineBufferLength),
                        removeHashComments: true,
                        builder,
                        arguments,
                        out _);
                    lineBufferLength = 0;
                }
                else
                {
                    if (lineBufferLength >= lineBuffer.Length)
                    {
                        var temp = new char[lineBuffer.Length * 2];
                        lineBuffer.CopyTo(temp.AsSpan());
                        lineBuffer = temp;
                    }

                    lineBuffer[lineBufferLength] = (char)ch;
                    lineBufferLength++;
                }
            }
        }

        /// <summary>
        /// True for the /noconfig option, which the compilers honor only on the command line and ignore, with a
        /// warning, when a response file contains it.
        /// </summary>
        public static bool IsNoConfigOption(string argument)
            => string.Equals(argument, "/noconfig", StringComparison.OrdinalIgnoreCase) || string.Equals(argument, "-noconfig", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The compilers' quote and backslash removal for an argument value (for example the path after '@').
        /// </summary>
        public static string RemoveQuotesAndSlashes(string argument, StringBuilder builder)
        {
            if (TryGetRangeWithoutSurroundingQuotes(argument.AsSpan(), out var start, out var length))
            {
                return argument.Substring(start, length);
            }

            builder.Length = 0;
            AppendWithoutQuotesAndSlashes(argument.AsSpan(), builder);
            return builder.ToString();
        }

        /// <summary>
        /// The common case: quotes only at the start and the end. Returns false when there is an interior quote.
        /// </summary>
        public static bool TryGetRangeWithoutSurroundingQuotes(ReadOnlySpan<char> argument, out int start, out int length)
        {
            start = 0;
            int end = argument.Length;

            while (end > 0 && argument[end - 1] == '"')
            {
                end--;
            }

            while (start < end && argument[start] == '"')
            {
                start++;
            }

            for (int i = start; i < end; i++)
            {
                if (argument[i] == '"')
                {
                    length = 0;
                    return false;
                }
            }

            length = end - start;
            return true;
        }

        /// <summary>
        /// Appends <paramref name="argument"/> without the quotes that are not escaped, interpreting backslashes
        /// before a quote as escapes. Mimics RemoveQuotes from the native C# compiler.
        /// </summary>
        public static void AppendWithoutQuotesAndSlashes(ReadOnlySpan<char> argument, StringBuilder builder)
        {
            var i = 0;
            while (i < argument.Length)
            {
                var cur = argument[i];
                switch (cur)
                {
                    case '\\':
                        processSlashes(builder, argument, ref i);
                        break;
                    case '"':
                        // Intentionally dropping quotes that don't have explicit escaping.
                        i++;
                        break;
                    default:
                        builder.Append(cur);
                        i++;
                        break;
                }
            }

            // Mimic behavior of the native function by the same name.
            static void processSlashes(StringBuilder builder, ReadOnlySpan<char> arg, ref int i)
            {
                var slashCount = 0;
                while (i < arg.Length && arg[i] == '\\')
                {
                    slashCount++;
                    i++;
                }

                if (i < arg.Length && arg[i] == '"')
                {
                    // Before a quote slashes are interpretted as escape sequences for other slashes so
                    // output one for every two.
                    while (slashCount >= 2)
                    {
                        builder.Append('\\');
                        slashCount -= 2;
                    }

                    // If there is an odd number of slashes then the quote is escaped and hence a part
                    // of the output.  Otherwise it is a normal quote and can be ignored. 
                    if (slashCount == 1)
                    {
                        // The quote is escaped so eat it.
                        builder.Append('"');
                    }

                    i++;
                }
                else
                {
                    // Slashes that aren't followed by quotes are simply slashes.
                    while (slashCount > 0)
                    {
                        builder.Append('\\');
                        slashCount--;
                    }
                }
            }
        }
    }
}
