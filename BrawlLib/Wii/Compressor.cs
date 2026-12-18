using AuroraLib.Compression;
using AuroraLib.Compression.Formats.Common;
using AuroraLib.Compression.Formats.Nintendo;
using AuroraLib.Compression.Interfaces;
using AuroraLib.Core;
using AuroraLib.Core.Format;
using AuroraLib.Core.IO;
using BrawlLib.Internal;
using BrawlLib.Internal.IO;
using BrawlLib.SSBB.ResourceNodes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace BrawlLib.Wii
{
    public static unsafe class Compressor
    {
        internal const string NONE = "None";

        internal static readonly FormatDictionary SupportedFormats = new FormatDictionary(new Assembly[]
        {
            typeof(LZSS).Assembly,    // Base algorithms assembly
            typeof(Yaz0).Assembly     // Nintendo algorithms assembly
            //typeof(PRS).Assembly     // Sega algorithms assembly
        });

        internal static IFormatInfo GetFormatInfo(string algo)
        {
            if (algo == NONE)
                return null;

            algo = algo.ToLower();
            foreach (var format in SupportedFormats.Values)
            {
                if (format.FullName.ToLower() == algo || format.MIMEType.ToString() == algo || format.Class?.Name.ToLower() == algo)
                {
                    return format;
                }
            }
            return null;
        }

        /// <summary>
        /// Formats that we display as a suggestion
        /// </summary>
        internal static List<string> FormatSuggestion = new List<string>()
        {
            NONE,
            new LZ10().Info.FullName,
            new LZ11().Info.FullName,
            new Yaz0().Info.FullName,
            new Yay0().Info.FullName,
            new HUF20().Info.FullName,
            new RLE30().Info.FullName,
            new LZ40().Info.FullName,
            new LZ60().Info.FullName,
            new ZLib().Info.FullName
        };

        public static FileMap TryExpand(ref DataSource dSource) => TryExpand(ref dSource, Path.GetFileName(dSource.Map?.FilePath));
        public static FileMap TryExpand(ref DataSource dSource, string fileName)
        {
            if (fileName == null) fileName = "."; // An empty name would result in formats without an identifier also being checked.
            Stream source = new ReadOnlySpan<byte>(dSource.Address, dSource.Length).AsReadOnlyStream();
            FileStream temp = null;

            // Try to identify the compression format.
            foreach (IFormatInfo format in SupportedFormats.Identify(source, fileName))
            {
                // Create an instance of the detected format.
                var decoder = format.CreateInstance();
                if (decoder is ICompressionAlgorithm algorithm)
                {
                    if (temp == null)
                        temp = new FileStream(Path.GetTempFileName(), FileMode.Open, FileAccess.ReadWrite, FileShare.Read, 0x8, FileOptions.RandomAccess | FileOptions.DeleteOnClose);

                    dSource.Compression = algorithm;
                    try
                    {
                        algorithm.Decompress(source, temp);
                        temp.Flush();
                        return FileMap.FromStream(temp);
                    }
                    // When a misidentification occurs.
                    catch (Exception) { }
                    temp.SetLength(0);
                    source.Position = 0;
                }
            }

            // Not compressed or not supported.
            dSource.Compression = null;
            temp?.Close();
            return null;
        }

        public static void Compact(ICompressionEncoder encoder, VoidPtr srcAddr, int srcLen, Stream outStream, CompressionSettings settings = default)
        {
            encoder.Compress(new Span<byte>(srcAddr, srcLen), outStream, settings);
            outStream.Flush();
        }
    }
}