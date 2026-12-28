namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Cache eviction with pinned items: the least recently used item leaves, but pinned ones never do. Shortcuts: the
    /// same without pinned items, and removing the item that was fetched first.
    /// </summary>
    public class ShelfFamily : IAlgorithmFamily
    {
        private static readonly int[] _Requests = new int[] { 14, 20, 26, 33, 40 };

        /// <inheritdoc />
        public string Id
        {
            get { return "shelf"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int places = random.Range(3, 4) + level / 4;
            List<string> books = "ABCDEFGHJKLM".Select(c => c.ToString()).ToList();
            books = random.Sample(books, places + random.Range(3, 4)).OrderBy(b => b, StringComparer.Ordinal).ToList();
            List<string> pinned = random.Sample(books, places - 2).OrderBy(b => b, StringComparer.Ordinal).ToList();
            List<string> requests = new List<string>();
            int count = _Requests[level - 1] + random.Next(5);
            while (requests.Count < count)
            {
                string book = random.Pick(books);
                if (requests.Count < 1 || requests[^1] != book) requests.Add(book);
            }
            StringBuilder sb = new StringBuilder();
            sb.Append("A reading room has a shelf with ").Append(places).Append(" places, empty at first. Readers ask for books in this order:\n\n").Append(String.Join(" ", requests));
            sb.Append("\n\nA book that is not on the shelf is fetched from the cellar and put on the shelf. When the shelf is full, one book goes back to the cellar first: the one whose last request is the longest ago. Reserved books (").Append(String.Join(", ", pinned))
                .Append(") are fetched like the others, but once on the shelf they never go back, so another book has to go. They do take up a place. How many times is a book fetched from the cellar?");
            return new AlgorithmProblem(sb.ToString(), "the number of fetches", Fetches(requests, places, pinned, true), Fetches(requests, places, new List<string>(), true), Fetches(requests, places, pinned, false));
        }

        private static string Fetches(List<string> requests, int places, List<string> pinned, bool recent)
        {
            // Oldest first.
            List<string> shelf = new List<string>();
            int fetches = 0;
            foreach (string book in requests)
            {
                bool there = shelf.Contains(book);
                if (there && recent)
                {
                    shelf.Remove(book);
                    shelf.Add(book);
                }
                if (there) continue;
                fetches++;
                if (shelf.Count >= places) shelf.Remove(shelf.First(b => !pinned.Contains(b)));
                shelf.Add(book);
            }
            return CodeText.I(fetches);
        }
    }
}
