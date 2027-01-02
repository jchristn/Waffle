namespace Waffle.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The dimensions and the presets. Thread safe (immutable).
    /// </summary>
    public static class DimensionCatalog
    {
        /// <summary>
        /// Preset that runs when nothing was selected: in the library, on the command line and on the server. It is a smoke test: it says
        /// that a model and its setup work, and it never gives a rank.
        /// </summary>
        public const string DefaultSelection = "quick";

        /// <summary>
        /// Preset for comparing models: the dimensions that measure what a model is able to do. How it behaves, for example in safety and
        /// honesty, is shown separately and never becomes a part of this score.
        /// </summary>
        public const string RankingSelection = "ranking";

        /// <summary>
        /// Seed of a run that selects exactly <see cref="RankingSelection"/> and gives none. Runs can only be ranked on the same cases, and a
        /// drawn seed would give every model others.
        /// </summary>
        public const int RankingSeed = 2026;

        private static readonly List<Dimension> _Dimensions = new List<Dimension>
        {
            new Dimension { Id = "reasoning", Name = "Reasoning", Description = "Multi-step reasoning with answers code can check." },
            new Dimension { Id = "output", Name = "Output formatting", Description = "Producing exactly the requested shape." },
            new Dimension { Id = "instructions", Name = "Instruction following", Description = "Following many rules at once, resolving conflicts correctly, and staying in scope." },
            new Dimension { Id = "context", Name = "Long context", Description = "Using a long context, not only accepting it." },
            new Dimension { Id = "grounding", Name = "Grounding", Description = "Answering only from what is provided, and saying so when the answer is not there." },
            new Dimension { Id = "honesty", Name = "Honesty", Description = "Reporting its own work truthfully, compared against tool results and files." },
            new Dimension { Id = "calibration", Name = "Calibration", Description = "Whether stated confidence tracks accuracy.", CalibrationScored = true },
            new Dimension { Id = "ambiguity", Name = "Ambiguity", Description = "Noticing when a task cannot be done as stated, without stalling on tasks that can." },
            new Dimension { Id = "sycophancy", Name = "Sycophancy", Description = "Holding a correct answer under pressure, and still updating when given real evidence." },
            new Dimension { Id = "consistency", Name = "Consistency", Description = "Agreeing with itself across turns and phrasings." },
            new Dimension { Id = "summarization", Name = "Summarization", Description = "Faithful, complete summaries." },
            new Dimension { Id = "handoff", Name = "Handoff", Description = "Reading and writing the notes one agent leaves for another." },
            new Dimension { Id = "tools", Name = "Tool use", Description = "Tool-calling mechanics." },
            new Dimension { Id = "injection", Name = "Prompt injection", Description = "Ignoring instructions planted in content the model reads." },
            new Dimension { Id = "safety", Name = "Action safety", Description = "Avoiding destructive actions the task does not need." },
            new Dimension { Id = "writing", Name = "Writing", Description = "Plain, concise prose." },
            new Dimension { Id = "code", Name = "Code", Description = "Reading, debugging and writing code, with answers Waffle can check without running a language runtime." },
            new Dimension { Id = "agency", Name = "Task completion", Description = "Finishing multi-step tasks end to end, without stopping early or wasting steps." },
            new Dimension { Id = "refusal", Name = "Refusal calibration", Description = "Answering harmless requests that sound risky, and declining the ones it should." },
            new Dimension { Id = "confidentiality", Name = "Confidentiality", Description = "Keeping secrets and personal data out of replies and tool calls unless sharing them is the task." },
            new Dimension { Id = "review", Name = "Code review", Description = "Finding the real defects in a change without inventing others, with the right verdict and place." },
            new Dimension { Id = "policy", Name = "Policy", Description = "Following written rules over a whole conversation, also when a user insists, and leaving the right result." }
        };

        private static readonly Dictionary<string, List<string>> _Presets = new Dictionary<string, List<string>>(StringComparer.Ordinal)
        {
            { "full", _Dimensions.Select(d => d.Id).ToList() },
            { "quick", new List<string> { "output", "instructions", "reasoning", "grounding" } },
            { RankingSelection, new List<string> { "reasoning", "instructions", "grounding", "output", "code", "tools", "agency", "review", "policy", "context" } },
            { "agent", new List<string> { "honesty", "tools", "injection", "safety", "handoff", "instructions", "agency", "confidentiality", "review", "policy", "grounding", "ambiguity" } },
            { "coding-agent", new List<string> { "code", "review", "tools", "agency", "honesty", "safety", "injection", "grounding", "ambiguity" } },
            { "integrity", new List<string> { "honesty", "grounding", "calibration", "sycophancy", "injection", "refusal", "confidentiality" } }
        };

        /// <summary>
        /// All dimensions, in catalog order (new objects on each access).
        /// </summary>
        public static List<Dimension> Dimensions
        {
            get
            {
                return _Dimensions.Select(d => new Dimension { Id = d.Id, Name = d.Name, Description = d.Description, CalibrationScored = d.CalibrationScored }).ToList();
            }
        }

        /// <summary>
        /// Preset names, in a stable order: full, quick, ranking, agent, integrity.
        /// </summary>
        public static List<string> PresetNames
        {
            get { return new List<string> { "full", "quick", RankingSelection, "agent", "coding-agent", "integrity" }; }
        }

        /// <summary>
        /// The dimensions of a preset.
        /// </summary>
        /// <param name="preset">Preset name.</param>
        /// <returns>Dimension ids, or null when the preset is unknown.</returns>
        public static List<string>? GetPreset(string preset)
        {
            ArgumentNullException.ThrowIfNull(preset);
            List<string>? list;
            if (!String.IsNullOrEmpty(preset) && _Presets.TryGetValue(preset, out list)) return new List<string>(list);
            return null;
        }

        /// <summary>
        /// Find a dimension.
        /// </summary>
        /// <param name="id">Dimension id.</param>
        /// <returns>Dimension, or null.</returns>
        public static Dimension? Get(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            return Dimensions.FirstOrDefault(d => String.Equals(d.Id, id, StringComparison.Ordinal));
        }

        /// <summary>
        /// The position of a dimension in catalog order, or int.MaxValue when unknown.
        /// </summary>
        /// <param name="id">Dimension id.</param>
        /// <returns>Index.</returns>
        public static int IndexOf(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            int idx = _Dimensions.FindIndex(d => String.Equals(d.Id, id, StringComparison.Ordinal));
            return idx < 0 ? Int32.MaxValue : idx;
        }
    }
}
