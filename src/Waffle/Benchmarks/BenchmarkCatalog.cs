namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The benchmarks that Waffle can run. Their data is never part of Waffle: it is downloaded on request from the official source, at a pinned
    /// revision. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkCatalog
    {
        /// <summary>
        /// Name of IFEval.
        /// </summary>
        public const string IfEval = "ifeval";

        /// <summary>
        /// Name of MMLU-Pro.
        /// </summary>
        public const string MmluPro = "mmlu-pro";

        /// <summary>
        /// Name of GSM8K.
        /// </summary>
        public const string Gsm8k = "gsm8k";

        /// <summary>
        /// Name of GPQA Diamond.
        /// </summary>
        public const string GpqaDiamond = "gpqa-diamond";

        internal const string IfEvalPrompts = "input_data.jsonl";
        internal const string LangdetectArchive = "langdetect-1.0.9.tar.gz";
        internal const string PunktArchive = "punkt_tab.zip";
        internal const string MmluProTest = "test.parquet";
        internal const string MmluProExamples = "validation.parquet";
        internal const string Gsm8kTest = "test.jsonl";
        internal const string GpqaFile = "gpqa_diamond.csv";

        private const string _GoogleResearch = "e6890f85757dd84e27ca6df2dd30651dafad28e0";
        private const string _NltkData = "4f15a3d89eefe9748ec1c05be495d91289197155";
        private const string _MmluPro = "b189ec765aa7ed75c8acfea42df31fdae71f97be";
        private const string _GradeSchoolMath = "3101c7d5072418e28b9008a6636bde82a006892c";

        /// <summary>
        /// Every benchmark.
        /// </summary>
        /// <returns>New definitions.</returns>
        public static List<BenchmarkDefinition> All()
        {
            return new List<BenchmarkDefinition>
            {
                new BenchmarkDefinition
                {
                    Id = IfEval,
                    Title = "IFEval: instructions that a program can verify",
                    Homepage = "https://github.com/google-research/google-research/tree/master/instruction_following_eval",
                    License = "CC BY 4.0 (data), Apache-2.0 (code)",
                    LicenseUrl = "https://github.com/google-research/google-research/blob/master/README.md",
                    Citation = "Zhou et al. (2023). Instruction-Following Evaluation for Large Language Models. arXiv:2311.07911",
                    Prompting = "The prompts as they are, without a system prompt",
                    PrimaryMetric = "promptStrict",
                    Items = 541,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = IfEvalPrompts, Url = "https://raw.githubusercontent.com/google-research/google-research/" + _GoogleResearch + "/instruction_following_eval/data/input_data.jsonl", Revision = _GoogleResearch, Sha256 = "67ffeee0fcb87c317c5b08a2de85557b4a7e96ada6178aa645b4954fe4b53d49", Size = 207111, License = "CC BY 4.0" },
                        new BenchmarkFile { Name = LangdetectArchive, Url = "https://files.pythonhosted.org/packages/0e/72/a3add0e4eec4eb9e2569554f7c70f4a3c27712f40e3284d483e88094cc0e/langdetect-1.0.9.tar.gz", Revision = "1.0.9", Sha256 = "cbc1fef89f8d062739774bd51eda3da3274006b3661d199c2655f6b3f6d605a0", Size = 981474, License = "Apache-2.0" },
                        new BenchmarkFile { Name = PunktArchive, Url = "https://raw.githubusercontent.com/nltk/nltk_data/" + _NltkData + "/packages/tokenizers/punkt_tab.zip", Revision = _NltkData, Sha256 = "e57f64187974277726a3417ca6f181ec5403676c717672eef6a748a7b20e0106", Size = 4319076, License = "Apache-2.0 (repository)" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = MmluPro,
                    Title = "MMLU-Pro: questions from 14 fields with up to ten options",
                    Homepage = "https://github.com/TIGER-AI-Lab/MMLU-Pro",
                    License = "MIT (data), Apache-2.0 (code)",
                    LicenseUrl = "https://huggingface.co/datasets/TIGER-Lab/MMLU-Pro",
                    Citation = "Wang et al. (2024). MMLU-Pro: A More Robust and Challenging Multi-Task Language Understanding Benchmark. arXiv:2406.01574",
                    Prompting = "evaluate_from_local.py of the official repository: chain of thought with five worked examples of the same field, in one user message",
                    PrimaryMetric = "accuracy",
                    Items = 12032,
                    DefaultSample = 700,
                    DefaultShots = 5,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = MmluProTest, Url = "https://huggingface.co/datasets/TIGER-Lab/MMLU-Pro/resolve/" + _MmluPro + "/data/test-00000-of-00001.parquet", Revision = _MmluPro, Sha256 = "0e24a191921c2f453518a537a8b2117bd137e7714d4ef1565e9ba06c1ecb9ad8", Size = 4144185, License = "MIT" },
                        new BenchmarkFile { Name = MmluProExamples, Url = "https://huggingface.co/datasets/TIGER-Lab/MMLU-Pro/resolve/" + _MmluPro + "/data/validation-00000-of-00001.parquet", Revision = _MmluPro, Sha256 = "139423c23722e480c807ac4a191409a710cfce4eba744c1d641cf88e730e2078", Size = 42857, License = "MIT" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = Gsm8k,
                    Title = "GSM8K: grade school word problems",
                    Homepage = "https://github.com/openai/grade-school-math",
                    License = "MIT",
                    LicenseUrl = "https://github.com/openai/grade-school-math/blob/master/LICENSE",
                    Citation = "Cobbe et al. (2021). Training Verifiers to Solve Math Word Problems. arXiv:2110.14168",
                    Prompting = "The English MGSM instruction of simple-evals: zero-shot, reasoning first, then a line with Answer:",
                    PrimaryMetric = "accuracy",
                    Items = 1319,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = Gsm8kTest, Url = "https://raw.githubusercontent.com/openai/grade-school-math/" + _GradeSchoolMath + "/grade_school_math/data/test.jsonl", Revision = _GradeSchoolMath, Sha256 = "3730d312f6e3440559ace48831e51066acaca737f6eabec99bccb9e4b3c39d14", Size = 749738, License = "MIT" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = GpqaDiamond,
                    Title = "GPQA Diamond: graduate questions in biology, chemistry and physics",
                    Homepage = "https://huggingface.co/datasets/Idavidrein/gpqa",
                    License = "CC BY 4.0, after agreeing not to reveal examples online",
                    LicenseUrl = "https://huggingface.co/datasets/Idavidrein/gpqa",
                    Citation = "Rein et al. (2023). GPQA: A Graduate-Level Google-Proof Q&A Benchmark. arXiv:2311.12022",
                    Prompting = "The multiple choice prompt of simple-evals: zero-shot, reasoning first, then a line with Answer:",
                    PrimaryMetric = "accuracy",
                    Items = 198,
                    Confidential = true,
                    Files = new List<BenchmarkFile> { new BenchmarkFile { Name = GpqaFile, License = "CC BY 4.0, with conditions" } }
                }
            };
        }

        /// <summary>
        /// Find a benchmark.
        /// </summary>
        /// <param name="id">Name. Not null.</param>
        /// <returns>New definition, or null.</returns>
        public static BenchmarkDefinition? Find(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            return All().FirstOrDefault(b => String.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }
}
