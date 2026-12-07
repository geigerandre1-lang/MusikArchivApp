using System;
using System.IO;
using System.Text;
using MusikArchivApp.Models;

namespace MusikArchivApp.Data
{
    /// <summary>
    /// Logische Notenpfade und Dateinamen. Dateiinhalte liegen in der SQLite-Datenbank.
    /// </summary>
    public static class SheetMusicPaths
    {
        public static readonly string[] SupportedExtensions = { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp" };

        public static string GetContentType(string fileName)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            return extension switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".tif" or ".tiff" => "image/tiff",
                ".bmp" => "image/bmp",
                _ => "application/octet-stream"
            };
        }

        public static string BuildLogicalPath(Piece piece)
        {
            var cabinet = string.IsNullOrWhiteSpace(piece.Cabinet) ? "?" : piece.Cabinet.Trim();
            var compartment = string.IsNullOrWhiteSpace(piece.Compartment) ? "?" : piece.Compartment.Trim();
            var slot = string.IsNullOrWhiteSpace(piece.Slot) ? "?" : piece.Slot.Trim();
            var title = string.IsNullOrWhiteSpace(piece.Title) ? "?" : piece.Title.Trim();
            return $"Noten / Schrank {cabinet} / Fach {compartment} / Einschub {slot} / {title}";
        }

        public static string BuildPhysicalFolderName(long pieceId, string title)
        {
            return $"{pieceId}_{SanitizePathSegment(title)}";
        }

        public static bool IsSupportedExtension(string filePath)
        {
            var extension = Path.GetExtension(filePath);
            if (string.IsNullOrWhiteSpace(extension))
            {
                return false;
            }

            foreach (var supported in SupportedExtensions)
            {
                if (extension.Equals(supported, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Legacy path-segment sanitizer for folder names: replaces OS-invalid filename
        /// characters with '-', keeps umlauts, truncates to 60 chars. Does not transliterate.
        /// </summary>
        public static string SanitizePathSegment(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "ohne-titel";
            }

            var invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(value.Trim().Length);
            foreach (var character in value.Trim())
            {
                builder.Append(Array.IndexOf(invalid, character) >= 0 ? '-' : character);
            }

            var sanitized = builder.ToString().Trim();
            if (sanitized.Length == 0)
            {
                return "ohne-titel";
            }

            return sanitized.Length > 60 ? sanitized[..60] : sanitized;
        }

        /// <summary>
        /// Filesystem-safe filename segment for digital notes.
        /// Transliterates German umlauts (ö→oe, ß→ss, …), maps spaces and special characters to '-',
        /// collapses repeated dashes, and capitalizes the first letter.
        /// Example: "auf der?höhe/solo" → "Auf-der-hoehe-solo"; "Flöte 1" → "Floete-1".
        /// </summary>
        public static string SanitizeFileNamePart(string? value, string fallback = "Ohne-Angabe")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }

            var source = TransliterateGerman(value.Trim());
            var builder = new StringBuilder(source.Length);
            var lastWasDash = false;

            foreach (var character in source)
            {
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                    lastWasDash = false;
                    continue;
                }

                // Keep '+' so Doppelnoten labels like Floete-1+Floete-2 stay readable.
                if (character == '+')
                {
                    if (builder.Length > 0 && !lastWasDash)
                    {
                        builder.Append('+');
                        lastWasDash = false;
                    }

                    continue;
                }

                // Spaces, existing hyphens, and other specials all become a single '-'.
                if (character == '-' || char.IsWhiteSpace(character) || IsFilenameSpecial(character))
                {
                    if (builder.Length == 0 || lastWasDash)
                    {
                        continue;
                    }

                    builder.Append('-');
                    lastWasDash = true;
                }
            }

            var sanitized = builder.ToString().Trim('-', '+');
            if (sanitized.Length == 0)
            {
                return fallback;
            }

            if (sanitized.Length > 80)
            {
                sanitized = sanitized[..80].TrimEnd('-', '+');
            }

            return CapitalizeFirst(sanitized);
        }

        /// <summary>
        /// Builds digital-note filenames as <c>Name_Arrangeur_Instrument.ext</c>.
        /// Example: title "auf der?höhe/solo", arranger "Wolfgang Treml", instrument "Flöte 1"
        /// → "Auf-der-hoehe-solo_Wolfgang-Treml_Floete-1.pdf"
        /// </summary>
        public static string GenerateFileName(Piece piece, string instrumentLabel, string extension)
        {
            var title = SanitizeFileNamePart(piece.Title, "Ohne-Titel");
            var arranger = SanitizeFileNamePart(piece.Arranger, "Ohne-Arrangeur");
            var instrument = SanitizeFileNamePart(instrumentLabel, "Ohne-Instrument");

            if (string.IsNullOrWhiteSpace(extension))
            {
                extension = string.Empty;
            }
            else if (!extension.StartsWith('.'))
            {
                extension = "." + extension;
            }

            return $"{title}_{arranger}_{instrument}{extension}";
        }

        public static string BuildRelativeStoredPath(long pieceId, string title, string fileName)
        {
            var folder = BuildPhysicalFolderName(pieceId, title);
            return Path.Combine("Noten", folder, fileName).Replace('\\', '/');
        }

        public static string ResolveStoredPath(string relativePath)
        {
            return Path.Combine(AppPaths.GetDataRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string TransliterateGerman(string value)
        {
            var builder = new StringBuilder(value.Length * 2);
            foreach (var character in value)
            {
                switch (character)
                {
                    case 'ä': builder.Append("ae"); break;
                    case 'ö': builder.Append("oe"); break;
                    case 'ü': builder.Append("ue"); break;
                    case 'Ä': builder.Append("Ae"); break;
                    case 'Ö': builder.Append("Oe"); break;
                    case 'Ü': builder.Append("Ue"); break;
                    case 'ß': builder.Append("ss"); break;
                    default: builder.Append(character); break;
                }
            }

            return builder.ToString();
        }

        private static bool IsFilenameSpecial(char character)
        {
            if (character is '/' or '\\' or '?' or '%' or '*' or ':' or '|' or '"' or '<' or '>' or '#' or '&' or '{' or '}' or '[' or ']' or '=' or ';' or '!' or '@' or '$' or '\'' or '`' or ',' or '.' or '_')
            {
                return true;
            }

            return Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0;
        }

        private static string CapitalizeFirst(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            if (char.IsLetter(value[0]) && char.IsLower(value[0]))
            {
                return char.ToUpperInvariant(value[0]) + value[1..];
            }

            return value;
        }
    }
}
