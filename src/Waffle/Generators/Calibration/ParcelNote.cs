namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// One note about parcels, and what it says about one of them.
    /// </summary>
    internal sealed class ParcelNote
    {
        private string _Kind = "";
        private string _Text = "";
        private string _Hint = "";
        private int _Parcel = 1;

        internal string Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.NotBlank(value); }
        }

        internal string Text
        {
            get { return _Text; }
            set { _Text = Guard.NotBlank(value); }
        }

        // What the question adds about the parcel, or an empty text.
        internal string Hint
        {
            get { return _Hint; }
            set { _Hint = value ?? ""; }
        }

        internal int Parcel
        {
            get { return _Parcel; }
            set { _Parcel = Math.Max(1, value); }
        }

        // The chance of each depot that the note leaves possible. Empty when it says nothing.
        internal SortedDictionary<string, Odds> Chances { get; } = new SortedDictionary<string, Odds>(StringComparer.Ordinal);

        // The likeliest depot, or null.
        internal string? Best
        {
            get { return Chances.Count < 1 ? null : Chances.OrderByDescending(c => c.Value.Share).First().Key; }
        }
    }
}
