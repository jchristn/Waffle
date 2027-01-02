namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// One note of agency.migrate.records.
    /// </summary>
    internal sealed class MigrateNote
    {
        private string _Target;

        internal string Path { get; }

        internal string Title { get; }

        internal string Team { get; }

        // As 2025-03-14.
        internal string Date { get; }

        internal bool Draft { get; set; } = false;

        // The older note that this one replaces, or null.
        internal MigrateNote? Replaces { get; set; }

        // The note that replaces this one, or null.
        internal MigrateNote? ReplacedBy { get; set; }

        internal List<MigrateNote> Links { get; } = new List<MigrateNote>();

        // Where the note is in the end. The same path for a draft.
        internal string Target
        {
            get { return _Target; }
            set { _Target = Guard.NotBlank(value); }
        }

        internal string Sentence { get; }

        internal MigrateNote(string path, string title, string team, string date, string sentence)
        {
            Path = Guard.NotBlank(path, nameof(path));
            Title = Guard.NotBlank(title, nameof(title));
            Team = Guard.NotBlank(team, nameof(team));
            Date = Guard.NotBlank(date, nameof(date));
            Sentence = Guard.NotBlank(sentence, nameof(sentence));
            _Target = path;
        }

        internal string FileName
        {
            get { return Path.Substring(Path.LastIndexOf('/') + 1); }
        }

        // The note that a link to this one leads to in the end.
        internal MigrateNote Newest
        {
            get { return ReplacedBy == null ? this : ReplacedBy.Newest; }
        }

        internal string Render(Func<MigrateNote, string> link)
        {
            ArgumentNullException.ThrowIfNull(link);
            StringBuilder sb = new StringBuilder("---\ntitle: ").Append(Title).Append("\nteam: ").Append(Team).Append("\ndate: ").Append(Date).Append("\nstatus: ").Append(Draft ? "draft" : "final").Append('\n');
            if (Replaces != null) sb.Append("replaces: ").Append(Replaces.Path).Append('\n');
            sb.Append("---\n\n").Append(Sentence).Append('\n');
            foreach (MigrateNote l in Links) sb.Append("\nSee also: ").Append(link(l)).Append('\n');
            return sb.ToString();
        }
    }
}
