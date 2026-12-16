using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace libfintx.Sepa.Helper
{
    public static class SepaHelper
    {
        public static string Escape(string str)
        {
            if (str == null)
                return null;

            // Zunächst sicherstellen, dass nur gemäß SEPA gültige Zeichen verwendet werden,
            // erst danach XML-escapen. In umgekehrter Reihenfolge würde aus "&amp;" durch das
            // Entfernen von '&' und ';' der Text "amp" (z.B. "A & B" -> "A amp B").
            var valid = ConvertToValidSepaString(str);
            return SecurityElement.Escape(valid);
        }

        /// <summary>
        /// Prüft eine EndToEndId gegen die Regeln der SEPA-Implementierungsrichtlinien: höchstens
        /// 35 Zeichen, nur die erlaubten Zeichen, kein '/' am Anfang oder Ende und kein "//".
        /// Der Wert wird unverändert zurückgegeben – anders als <see cref="Escape"/> wird nichts
        /// umgeschrieben, denn die Kennung muss so zurückkommen, wie der Aufrufer sie gesetzt hat.
        /// </summary>
        public static string ValidateEndToEndId(string endToEndId)
        {
            if (endToEndId == null)
                throw new ArgumentNullException(nameof(endToEndId));

            if (endToEndId.Length > 35)
                throw new ArgumentException(
                    "Die EndToEndId darf höchstens 35 Zeichen lang sein.", nameof(endToEndId));

            if (endToEndId.StartsWith("/", StringComparison.Ordinal)
                || endToEndId.EndsWith("/", StringComparison.Ordinal)
                || endToEndId.Contains("//"))
                throw new ArgumentException(
                    "Die EndToEndId darf nicht mit '/' beginnen oder enden und kein '//' enthalten.",
                    nameof(endToEndId));

            if (!Regex.Match(endToEndId, @"\A[a-zA-Z0-9/\-?:().,'+ ]*\z").Success)
                throw new ArgumentException(
                    "Die EndToEndId enthält ein unzulässiges Zeichen. Erlaubt sind a-z, A-Z, 0-9, "
                    + "Leerzeichen sowie / - ? : ( ) . , ' +.", nameof(endToEndId));

            return endToEndId;
        }

        public static string ConvertToValidSepaString(string str)
        {
            return new string(str.Select(c => ConvertToValidSepaString(c)).SelectMany(s => s).ToArray());
        }

        /// <summary>
        /// Hier findet kein XML-Escaping statt, sondern es wird sichergestellt, dass nur die in SEPA gültigen Zeichen verwendet werden.
        /// </summary>
        /// <param name="c"></param>
        /// <returns></returns>
        private static string ConvertToValidSepaString(char c)
        {
            switch (c)
            {
                case 'Ä': return "Ae";
                case 'Ö': return "Oe";
                case 'Ü': return "Ue";
                case 'ä': return "ae";
                case 'ö': return "oe";
                case 'ü': return "ue";
                case 'ß': return "ss";
            }

            if (!Regex.Match($"{c}", @"^[\sa-zA-Z0-9/?:\(\)\.,'+-]$").Success)
                return string.Empty;

            return $"{c}";
        }
    }
}