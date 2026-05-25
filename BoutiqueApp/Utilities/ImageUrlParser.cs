using System;
using System.Collections.Generic;
using System.Linq;

namespace BoutiqueApp.Utilities
{
    public static class ImageUrlParser
    {
        private static readonly char[] Separators = { ',', ';', '\r', '\n' };

        public static List<string> Parse(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return new List<string>();
            }

            return value
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .ToList();
        }

        public static List<string> Parse(IEnumerable<string>? values)
        {
            if (values == null)
            {
                return new List<string>();
            }

            return values
                .SelectMany(item => Parse(item))
                .ToList();
        }

        public static List<string> Parse(object? value)
        {
            return value switch
            {
                string text => Parse(text),
                IEnumerable<string> items => Parse(items),
                _ => new List<string>()
            };
        }
    }
}
