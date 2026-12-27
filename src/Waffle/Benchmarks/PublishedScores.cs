namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Published scores of models that people run on their own computers. The values were written down before Waffle ran a benchmark,
    /// except where a comment says otherwise, and are never changed to fit a result. Thread safe.
    /// </summary>
    public static class PublishedScores
    {
        private const string _Phi4Report = "https://arxiv.org/abs/2412.08905";
        private const string _Gemma3Report = "https://arxiv.org/abs/2503.19786";
        private const string _Llama33Card = "https://github.com/meta-llama/llama-models/blob/main/models/llama3_3/MODEL_CARD.md";
        private const string _GptOssCard = "https://arxiv.org/abs/2508.10925";
        private const string _Leaderboard = "https://huggingface.co/datasets/open-llm-leaderboard/contents";
        private const string _LeaderboardPrompt = "zero-shot, chat template, greedy, lm-evaluation-harness (leaderboard_ifeval), at most 1280 output tokens";
        private const string _Qwen3Report = "https://arxiv.org/abs/2505.09388";
        private const string _Lfm2Report = "https://arxiv.org/abs/2511.23404";
        private const string _NotStated = "not stated";

        /// <summary>
        /// Every score. The list cannot be changed.
        /// </summary>
        public static IReadOnlyList<PublishedScore> All { get; } = Create().AsReadOnly();

        private static List<PublishedScore> Create()
        {
            string[] phi4 = new string[] { "phi4", "phi4:14b", "phi-4", "microsoft/phi-4" };
            string[] gemma4b = new string[] { "gemma3:4b", "gemma-3-4b-it", "google/gemma-3-4b-it" };
            string[] gemma27b = new string[] { "gemma3:27b", "gemma-3-27b-it", "google/gemma-3-27b-it" };
            string[] llama = new string[] { "llama3.3", "llama3.3:70b", "Llama-3.3-70B-Instruct", "meta-llama/Llama-3.3-70B-Instruct" };
            string[] oss = new string[] { "gpt-oss:20b", "gpt-oss-20b", "openai/gpt-oss-20b" };
            const string internalPrompt = "Microsoft's internal framework, prompts and extraction (section 6)";
            const string simpleEvals = "simple-evals, zero-shot chain of thought";
            List<PublishedScore> ret = new List<PublishedScore>
            {
                Official("phi4-ifeval", "ifeval", "phi-4", phi4, "promptStrict", false, 0.630, _Phi4Report, "Table 1", internalPrompt),
                Official("phi4-mmlu-pro", "mmlu-pro", "phi-4", phi4, "accuracy", false, 0.704, _Phi4Report, "Table 1", internalPrompt),
                Official("phi4-gpqa", "gpqa-diamond", "phi-4", phi4, "accuracy", true, 0.561, _Phi4Report, "Table 1", simpleEvals + ", temperature 0.5"),

                Official("gemma3-4b-ifeval", "ifeval", "Gemma 3 4B IT", gemma4b, "promptStrict", false, 0.902, _Gemma3Report, "Table 18; settings in Table 21", "zero-shot"),
                Official("gemma3-4b-mmlu-pro", "mmlu-pro", "Gemma 3 4B IT", gemma4b, "accuracy", false, 0.436, _Gemma3Report, "Table 6", "not stated for the instruction-tuned models"),
                Official("gemma3-4b-gsm8k", "gsm8k", "Gemma 3 4B IT", gemma4b, "accuracy", false, 0.892, _Gemma3Report, "Table 18; settings in Table 21", "zero-shot chain of thought, prompt not stated"),
                Official("gemma3-4b-gpqa", "gpqa-diamond", "Gemma 3 4B IT", gemma4b, "accuracy", false, 0.308, _Gemma3Report, "Table 6; settings in Table 21", "zero-shot chain of thought, prompt not stated"),
                Official("gemma3-27b-ifeval", "ifeval", "Gemma 3 27B IT", gemma27b, "promptStrict", false, 0.904, _Gemma3Report, "Table 18; settings in Table 21", "zero-shot"),
                Official("gemma3-27b-mmlu-pro", "mmlu-pro", "Gemma 3 27B IT", gemma27b, "accuracy", false, 0.675, _Gemma3Report, "Table 6", "not stated for the instruction-tuned models"),
                Official("gemma3-27b-gsm8k", "gsm8k", "Gemma 3 27B IT", gemma27b, "accuracy", false, 0.959, _Gemma3Report, "Table 18; settings in Table 21", "zero-shot chain of thought, prompt not stated"),
                Official("gemma3-27b-gpqa", "gpqa-diamond", "Gemma 3 27B IT", gemma27b, "accuracy", false, 0.424, _Gemma3Report, "Table 6; settings in Table 21", "zero-shot chain of thought, prompt not stated"),

                // eval_details.md beside the model card: the score is the average of prompt and instruction level, strict and loose.
                Official("llama33-ifeval", "ifeval", "Llama 3.3 70B Instruct", llama, "meanOfFour", true, 0.921, _Llama33Card, "Instruction tuned models; metric in eval_details.md, IFEval", "zero-shot"),
                Official("llama33-mmlu-pro", "mmlu-pro", "Llama 3.3 70B Instruct", llama, "macroAccuracy", true, 0.689, _Llama33Card, "Instruction tuned models", "5-shot chain of thought"),
                Official("llama33-gpqa", "gpqa-diamond", "Llama 3.3 70B Instruct", llama, "accuracy", true, 0.505, _Llama33Card, "Instruction tuned models", "zero-shot chain of thought"),

                Independent("llama33-ifeval-microsoft", "ifeval", "Llama-3.3 70b instruct", llama, false, 0.893, _Phi4Report, "Table 1", internalPrompt, _NotStated),
                Independent("llama33-mmlu-pro-microsoft", "mmlu-pro", "Llama-3.3 70b instruct", llama, false, 0.644, _Phi4Report, "Table 1", internalPrompt, _NotStated),
                Independent("llama33-ifeval-leaderboard", "ifeval", "meta-llama/Llama-3.3-70B-Instruct", llama, true, 0.8998, _Leaderboard, "column IFEval", _LeaderboardPrompt, "bfloat16"),
                // The rows of microsoft/phi-4 itself say 5.9 and 4.9 percent, a run that failed. These are copies with a corrected tokenizer.
                Independent("phi4-ifeval-leaderboard", "ifeval", "unsloth/phi-4", phi4, true, 0.6882, _Leaderboard, "column IFEval", _LeaderboardPrompt, "bfloat16"),
                Independent("phi4-ifeval-leaderboard-4bit", "ifeval", "unsloth/phi-4-bnb-4bit", phi4, true, 0.6730, _Leaderboard, "column IFEval", _LeaderboardPrompt, "4 bits (bitsandbytes)"),
                // The five scores of the Qwen3 and LFM2 reports were found and added after the first fifth of the first run, IFEval with gemma3:4b, and
                // before every other run.
                Independent("phi4-ifeval-qwen", "ifeval", "Phi-4", phi4, true, 0.621, _Qwen3Report, "Table 16 (non-thinking), IFEval strict prompt", "not stated", _NotStated),
                Independent("gemma3-27b-ifeval-qwen", "ifeval", "Gemma-3-27B-IT", gemma27b, true, 0.806, _Qwen3Report, "Table 16 (non-thinking), IFEval strict prompt", "not stated", _NotStated),
                MeanOfFour("gemma3-4b-ifeval-liquid", "Gemma-3-4B", gemma4b, 0.7685, _Lfm2Report, "Table 7; settings in appendix C", "zero-shot, greedy, at most 4096 output tokens"),
                Independent("gemma3-4b-mmlu-pro-liquid", "mmlu-pro", "Gemma-3-4B", gemma4b, true, 0.3476, _Lfm2Report, "Table 7; settings in appendix C", "5-shot chain of thought as a conversation, greedy", _NotStated),
                Independent("gemma3-4b-gsm8k-liquid", "gsm8k", "Gemma-3-4B", gemma4b, true, 0.8992, _Lfm2Report, "Table 7; settings in appendix C", "5-shot as a conversation, asks for a \\boxed answer", _NotStated),
                Independent("phi4-gsm8k-redhat", "gsm8k", "microsoft/phi-4", phi4, true, 0.9007, "https://huggingface.co/RedHatAI/phi-4-quantized.w4a16", "Evaluation, GSM-8K, column of the original model", "5-shot, lm-evaluation-harness, strict match", _NotStated),
                Independent("phi4-gsm8k-redhat-4bit", "gsm8k", "RedHatAI/phi-4-quantized.w4a16", phi4, true, 0.8969, "https://huggingface.co/RedHatAI/phi-4-quantized.w4a16", "Evaluation, GSM-8K", "5-shot, lm-evaluation-harness, strict match", "4 bits (w4a16)"),
                Independent("gemma3-4b-gsm8k-redhat", "gsm8k", "google/gemma-3-4b-it", gemma4b, true, 0.7612, "https://huggingface.co/RedHatAI/gemma-3-4b-it-quantized.w4a16", "Accuracy, GSM8K, column of the original model", "lm-evaluation-harness, prompt not stated", _NotStated),
                Independent("gemma3-27b-gsm8k-redhat", "gsm8k", "google/gemma-3-27b-it", gemma27b, true, 0.9212, "https://huggingface.co/RedHatAI/gemma-3-27b-it-quantized.w4a16", "Accuracy, GSM8K, column of the original model", "lm-evaluation-harness, prompt not stated", _NotStated),
                Independent("llama33-gsm8k-redhat", "gsm8k", "meta-llama/Llama-3.3-70B-Instruct", llama, true, 0.9416, "https://huggingface.co/RedHatAI/Llama-3.3-70B-Instruct-quantized.w4a16", "Evaluation, GSM-8K, column of the original model", "8-shot chain of thought, lm-evaluation-harness, strict match", _NotStated)
            };
            string[] efforts = new string[] { "low", "medium", "high" };
            double[] values = new double[] { 0.568, 0.660, 0.715 };
            for (int i = 0; i < efforts.Length; i++)
            {
                PublishedScore p = Official("gpt-oss-20b-gpqa-" + efforts[i], "gpqa-diamond", "gpt-oss-20b", oss, "accuracy", true, values[i], _GptOssCard, "table of evaluations by reasoning effort, GPQA Diamond (no tools)", "zero-shot, prompt not stated");
                p.ReasoningEffort = efforts[i];
                p.Precision = "MXFP4, as released";
                ret.Add(p);
            }
            return ret;
        }

        private static PublishedScore Official(string id, string benchmark, string model, string[] names, string metric, bool stated, double value, string source, string place, string prompt)
        {
            return new PublishedScore { Id = id, Benchmark = benchmark, Model = model, Names = new List<string>(names), Official = true, Metric = metric, MetricStated = stated, Value = value, Source = source, Place = place, Prompt = prompt, Precision = _NotStated };
        }

        private static PublishedScore MeanOfFour(string id, string model, string[] names, double value, string source, string place, string prompt)
        {
            PublishedScore ret = Independent(id, BenchmarkCatalog.IfEval, model, names, true, value, source, place, prompt, _NotStated);
            ret.Metric = "meanOfFour";
            return ret;
        }

        private static PublishedScore Independent(string id, string benchmark, string model, string[] names, bool stated, double value, string source, string place, string prompt, string precision)
        {
            PublishedScore ret = Official(id, benchmark, model, names, String.Equals(benchmark, "ifeval", StringComparison.Ordinal) ? "promptStrict" : "accuracy", stated, value, source, place, prompt);
            ret.Official = false;
            ret.Precision = precision;
            return ret;
        }
    }
}
