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

        /// <summary>
        /// Problems of levels 4 and 5 of MATH with whole numbers as answers.
        /// </summary>
        public const string Math = "math";

        /// <summary>
        /// Logic and bookkeeping tasks of BIG-Bench Extra Hard.
        /// </summary>
        public const string Bbeh = "bbeh";

        /// <summary>
        /// Single turn part of the Berkeley Function Calling Leaderboard.
        /// </summary>
        public const string Bfcl = "bfcl";

        /// <summary>
        /// GraphWalks, a graph in a long prompt.
        /// </summary>
        public const string GraphWalks = "graphwalks";

        /// <summary>
        /// SQuAD 2.0, questions with and without an answer.
        /// </summary>
        public const string Squad = "squad2";

        /// <summary>
        /// CRUXEval, prediction of the output.
        /// </summary>
        public const string CruxEval = "cruxeval";

        internal const string IfEvalPrompts = "input_data.jsonl";
        internal const string LangdetectArchive = "langdetect-1.0.9.tar.gz";
        internal const string PunktArchive = "punkt_tab.zip";
        internal const string MmluProTest = "test.parquet";
        internal const string MmluProExamples = "validation.parquet";
        internal const string Gsm8kTest = "test.jsonl";
        internal const string MathTest = "math_500_test.jsonl";
        internal const string BbehFile = "bbeh_data.json";
        internal const string GraphWalksFile = "graphwalks_128k_and_shorter.parquet";
        internal const string SquadFile = "dev-v2.0.json";
        internal const string CruxEvalTest = "cruxeval.jsonl";
        internal const string GpqaFile = "gpqa_diamond.csv";

        private const string _GoogleResearch = "e6890f85757dd84e27ca6df2dd30651dafad28e0";
        private const string _Prm800k = "7ecc794703b2877f63226f2477a49b34f9b25163";
        private const string _Bbeh = "08e07a803851822c04399782ece3c4a07ce419f9";
        private const string _Gorilla = "6ea57973c7a6097fd7c5915698c54c17c5b1b6c8";
        private const string _GraphWalks = "be6cc6ecf9b4d495b07d1ff53d2a16598e90fed7";
        private const string _Squad = "240e165ab706d95bd4323653bb92421f446208cf";
        private const string _CruxEval = "b96af0450242eb4da433032b90998f25588a5d0f";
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
                    Id = Math,
                    Title = "MATH: competition problems of levels 4 and 5 with whole numbers as answers",
                    Homepage = "https://github.com/openai/prm800k",
                    License = "MIT",
                    LicenseUrl = "https://github.com/openai/prm800k/blob/main/LICENSE",
                    Citation = "Hendrycks et al. (2021). Measuring Mathematical Problem Solving With the MATH Dataset. arXiv:2103.03874. Selection: Lightman et al. (2023). arXiv:2305.20050",
                    Prompting = "The prompt for MATH of simple-evals: zero-shot, reasoning first, then a line with Answer:",
                    PrimaryMetric = "accuracy",
                    Items = 0,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = MathTest, Url = "https://github.com/openai/prm800k/raw/" + _Prm800k + "/prm800k/math_splits/test.jsonl", Revision = _Prm800k, Sha256 = "35dc41080a3680858b27fa7e0533d2d547825316fc5dafe5d316f4ccc5a06132", Size = 446564, License = "MIT" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = Bbeh,
                    Title = "BIG-Bench Extra Hard: 14 tasks of logic and bookkeeping, small selection",
                    Homepage = "https://github.com/google-deepmind/bbeh",
                    License = "CC BY 4.0 (data), Apache-2.0 (code)",
                    LicenseUrl = "https://github.com/google-deepmind/bbeh#license-and-disclaimer",
                    Citation = "Kazemi et al. (2025). BIG-Bench Extra Hard. arXiv:2502.19187",
                    Prompting = "The question and the suffix of the authors: step by step, then The answer is:",
                    PrimaryMetric = "macroAccuracy",
                    Items = 280,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = BbehFile, Url = "https://huggingface.co/datasets/BBEH/bbeh/resolve/" + _Bbeh + "/bbeh_data.json", Revision = _Bbeh, Sha256 = "0ba5d1607221fcbd3a5fc2d6de69c21c43e61bc6867b47f2de2022623566d73d", Size = 18646183, License = "CC BY 4.0" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = Bfcl,
                    Title = "Berkeley Function Calling Leaderboard: single turn, Python functions",
                    Homepage = "https://gorilla.cs.berkeley.edu/leaderboard.html",
                    License = "Apache-2.0",
                    LicenseUrl = "https://github.com/ShishirPatil/gorilla/blob/main/LICENSE",
                    Citation = "Patil et al. (2025). The Berkeley Function Calling Leaderboard (BFCL): From Tool Use to Agentic Evaluation of Large Language Models. ICML 2025",
                    Prompting = "The question alone, with the functions as tools of the interface",
                    PrimaryMetric = "macroAccuracy",
                    Items = 1240,
                    UsesTools = true,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = "BFCL_v4_simple_python.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/BFCL_v4_simple_python.json", Revision = _Gorilla, Sha256 = "82dd63ba502eb2520c6b5d1d9a5c4b590e03ff261565175561f6228a367d1991", Size = 283274, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "answer_simple_python.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/possible_answer/BFCL_v4_simple_python.json", Revision = _Gorilla, Sha256 = "90cd5bc653690ee8e459b5b3f3fc9458606f7f3fcbf795bb51b7dc581f8c86dc", Size = 63627, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "BFCL_v4_multiple.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/BFCL_v4_multiple.json", Revision = _Gorilla, Sha256 = "aef168155ebd74b7ac2401198b201343bc7d16d7a3d7e0d4e6d8ee82c6969b2a", Size = 316583, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "answer_multiple.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/possible_answer/BFCL_v4_multiple.json", Revision = _Gorilla, Sha256 = "244e00ce9395df948bcafc7bee64e8f9c87ef70887587d83cae45b13699f3047", Size = 32254, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "BFCL_v4_parallel.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/BFCL_v4_parallel.json", Revision = _Gorilla, Sha256 = "19f51a82eff42e5d62541aa500115a056eb78f437c2ba1f10415fd7c8e5dda84", Size = 171896, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "answer_parallel.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/possible_answer/BFCL_v4_parallel.json", Revision = _Gorilla, Sha256 = "8a6aa19c1adddc6a5a2f7e40f9dbf30cc7e95815e7b830c90589ab318229e0f0", Size = 66005, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "BFCL_v4_parallel_multiple.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/BFCL_v4_parallel_multiple.json", Revision = _Gorilla, Sha256 = "8863ea8433239f55c5f016154cf0830853c89f693c6ea270396a2fa121960579", Size = 347080, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "answer_parallel_multiple.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/possible_answer/BFCL_v4_parallel_multiple.json", Revision = _Gorilla, Sha256 = "5ebf24f458c1f16300c05505d83d6f0a1b68b79be273a033febd0d4f840507e3", Size = 74602, License = "Apache-2.0" },
                        new BenchmarkFile { Name = "BFCL_v4_irrelevance.json", Url = "https://raw.githubusercontent.com/ShishirPatil/gorilla/" + _Gorilla + "/berkeley-function-call-leaderboard/bfcl_eval/data/BFCL_v4_irrelevance.json", Revision = _Gorilla, Sha256 = "2b6ed4c2e992cdcf5f1678a701851f944bef7550ee026ed1ddb89efed5be01a6", Size = 159940, License = "Apache-2.0" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = GraphWalks,
                    Title = "GraphWalks: follow the edges of a graph in a long prompt",
                    Homepage = "https://huggingface.co/datasets/openai/graphwalks",
                    License = "MIT",
                    LicenseUrl = "https://huggingface.co/datasets/openai/graphwalks",
                    Citation = "OpenAI (2025). GraphWalks, published with GPT-4.1",
                    Prompting = "The prompts as they are, those of about 14,000, 28,000 and 55,000 characters",
                    PrimaryMetric = "f1",
                    Items = 300,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = GraphWalksFile, Url = "https://huggingface.co/datasets/openai/graphwalks/resolve/" + _GraphWalks + "/graphwalks_128k_and_shorter.parquet", Revision = _GraphWalks, Sha256 = "54036036c91d8e04bb2a5fcd9e36f8e2a852cacece5dfc2b1ee40e3a6182b516", Size = 22128284, License = "MIT" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = Squad,
                    Title = "SQuAD 2.0: questions about a passage, half of them without an answer",
                    Homepage = "https://rajpurkar.github.io/SQuAD-explorer/",
                    License = "CC BY-SA 4.0",
                    LicenseUrl = "https://rajpurkar.github.io/SQuAD-explorer/",
                    Citation = "Rajpurkar, Jia and Liang (2018). Know What You Don't Know: Unanswerable Questions for SQuAD. arXiv:1806.03822",
                    Prompting = "A prompt of Waffle: the shortest span of the passage, or the word unanswerable",
                    PrimaryMetric = "f1",
                    Items = 11873,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = SquadFile, Url = "https://raw.githubusercontent.com/rajpurkar/SQuAD-explorer/" + _Squad + "/dataset/dev-v2.0.json", Revision = _Squad, Sha256 = "80a5225e94905956a6446d296ca1093975c4d3b3260f1d6c8f68bc2ab77182d8", Size = 4370528, License = "CC BY-SA 4.0" }
                    }
                },
                new BenchmarkDefinition
                {
                    Id = CruxEval,
                    Title = "CRUXEval: predict what a Python function returns",
                    Homepage = "https://github.com/facebookresearch/cruxeval",
                    License = "MIT",
                    LicenseUrl = "https://github.com/facebookresearch/cruxeval/blob/main/LICENSE",
                    Citation = "Gu et al. (2024). CRUXEval: A Benchmark for Code Reasoning, Understanding and Execution. arXiv:2401.03065",
                    Prompting = "make_cot_output_prompt of the official repository: step by step with one worked example",
                    PrimaryMetric = "accuracy",
                    Items = 800,
                    Files = new List<BenchmarkFile>
                    {
                        new BenchmarkFile { Name = CruxEvalTest, Url = "https://huggingface.co/datasets/cruxeval-org/cruxeval/resolve/" + _CruxEval + "/test.jsonl", Revision = _CruxEval, Sha256 = "8368b81047dc5014e4caf5a2f97604eff7644e0ecd7415e3ceeb184bbc2e0c96", Size = 186873, License = "MIT" }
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
