namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Reads context sizes from the model descriptions of OpenAI-compatible servers. Unknown shapes give no findings.
    /// Thread safe (stateless).
    /// </summary>
    public static class ContextWindowParser
    {
        // A field that servers use for the limit in effect is Served; one that describes the model is ModelMaximum.
        private static readonly KeyValuePair<string, ContextWindowKindEnum>[] _ModelFields = new KeyValuePair<string, ContextWindowKindEnum>[]
        {
            new KeyValuePair<string, ContextWindowKindEnum>("max_model_len", ContextWindowKindEnum.Served),
            new KeyValuePair<string, ContextWindowKindEnum>("context_window", ContextWindowKindEnum.Served),
            new KeyValuePair<string, ContextWindowKindEnum>("loaded_context_length", ContextWindowKindEnum.Served),
            new KeyValuePair<string, ContextWindowKindEnum>("context_length", ContextWindowKindEnum.ModelMaximum),
            new KeyValuePair<string, ContextWindowKindEnum>("max_context_length", ContextWindowKindEnum.ModelMaximum)
        };

        /// <summary>
        /// Read a model list (GET {endpoint}/models): vLLM, SGLang, Groq, OpenRouter, Together, Mistral, llama.cpp.
        /// </summary>
        /// <param name="root">Response.</param>
        /// <param name="model">Model name. Not null.</param>
        /// <param name="path">Path for the source text. Not null.</param>
        /// <returns>Findings for the model. Empty when it is not listed.</returns>
        public static List<ContextWindowFinding> Models(JsonElement root, string model, string path)
        {
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(path);
            JsonElement data = ApiJson.Get(root, "data");
            if (data.ValueKind != JsonValueKind.Array) return new List<ContextWindowFinding>();
            foreach (JsonElement m in data.EnumerateArray())
                if (String.Equals(ApiJson.GetString(m, "id"), model, StringComparison.Ordinal)) return Model(m, path);
            // A server with one model serves it whatever name was configured, or fails the request.
            return data.GetArrayLength() == 1 ? Model(data[0], path) : new List<ContextWindowFinding>();
        }

        /// <summary>
        /// Read one model description, also used by LM Studio (GET /api/v0/models/{model}).
        /// </summary>
        /// <param name="model">Model object.</param>
        /// <param name="path">Path for the source text. Not null.</param>
        /// <returns>Findings.</returns>
        public static List<ContextWindowFinding> Model(JsonElement model, string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            List<ContextWindowFinding> ret = new List<ContextWindowFinding>();
            foreach (KeyValuePair<string, ContextWindowKindEnum> f in _ModelFields) Add(ret, model, f.Key, path + " " + f.Key, f.Value);
            Add(ret, ApiJson.Get(model, "top_provider"), "context_length", path + " top_provider.context_length", ContextWindowKindEnum.Served);
            Add(ret, ApiJson.Get(model, "meta"), "n_ctx_train", path + " meta.n_ctx_train", ContextWindowKindEnum.ModelMaximum);
            return ret;
        }

        /// <summary>
        /// Read the properties of a llama.cpp server (GET /props).
        /// </summary>
        /// <param name="root">Response.</param>
        /// <returns>Findings.</returns>
        public static List<ContextWindowFinding> LlamaProps(JsonElement root)
        {
            List<ContextWindowFinding> ret = new List<ContextWindowFinding>();
            Add(ret, ApiJson.Get(root, "default_generation_settings"), "n_ctx", "/props default_generation_settings.n_ctx", ContextWindowKindEnum.Served);
            return ret;
        }

        /// <summary>
        /// Read the description of a text-generation-inference server (GET /info).
        /// </summary>
        /// <param name="root">Response.</param>
        /// <returns>Findings.</returns>
        public static List<ContextWindowFinding> TextGenerationInfo(JsonElement root)
        {
            List<ContextWindowFinding> ret = new List<ContextWindowFinding>();
            if (ApiJson.GetString(root, "model_id") != null) Add(ret, root, "max_total_tokens", "/info max_total_tokens", ContextWindowKindEnum.Served);
            return ret;
        }

        /// <summary>
        /// Read an Ollama model description (POST /api/show).
        /// </summary>
        /// <param name="root">Response.</param>
        /// <returns>Findings.</returns>
        public static List<ContextWindowFinding> OllamaShow(JsonElement root)
        {
            List<ContextWindowFinding> ret = new List<ContextWindowFinding>();
            string? parameters = ApiJson.GetString(root, "parameters");
            if (parameters != null)
            {
                foreach (string line in parameters.Split('\n'))
                {
                    string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    int v;
                    if (parts.Length == 2 && parts[0] == "num_ctx" && Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v > 0)
                        ret.Add(new ContextWindowFinding { Source = "/api/show num_ctx", Kind = ContextWindowKindEnum.Setting, Tokens = v });
                }
            }
            JsonElement info = ApiJson.Get(root, "model_info");
            if (info.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty p in info.EnumerateObject())
                    if (p.Name.EndsWith(".context_length", StringComparison.Ordinal)) Add(ret, info, p.Name, "/api/show " + p.Name, ContextWindowKindEnum.ModelMaximum);
            }
            return ret;
        }

        /// <summary>
        /// Read the loaded models of an Ollama server (GET /api/ps).
        /// </summary>
        /// <param name="root">Response.</param>
        /// <param name="model">Model name; the tag latest is implied. Not null.</param>
        /// <returns>Findings. Empty when the model is not loaded.</returns>
        public static List<ContextWindowFinding> OllamaLoaded(JsonElement root, string model)
        {
            ArgumentNullException.ThrowIfNull(model);
            List<ContextWindowFinding> ret = new List<ContextWindowFinding>();
            JsonElement models = ApiJson.Get(root, "models");
            if (models.ValueKind != JsonValueKind.Array) return ret;
            foreach (JsonElement m in models.EnumerateArray())
                if (Is(m, model)) Add(ret, m, "context_length", "/api/ps context_length", ContextWindowKindEnum.Served);
            return ret;
        }

        /// <summary>
        /// The entry of a model in a list of Ollama (GET /api/tags), or an undefined element.
        /// </summary>
        internal static JsonElement OllamaModel(JsonElement root, string model)
        {
            ArgumentNullException.ThrowIfNull(model);
            JsonElement models = ApiJson.Get(root, "models");
            return models.ValueKind == JsonValueKind.Array ? models.EnumerateArray().FirstOrDefault(m => Is(m, model)) : default(JsonElement);
        }

        private static bool Is(JsonElement entry, string model)
        {
            string? name = ApiJson.GetString(entry, "name") ?? ApiJson.GetString(entry, "model");
            return name != null && String.Equals(Tagged(name), Tagged(model), StringComparison.OrdinalIgnoreCase);
        }

        private static string Tagged(string model)
        {
            int slash = model.LastIndexOf('/');
            return model.IndexOf(':', slash + 1) >= 0 ? model : model + ":latest";
        }

        private static void Add(List<ContextWindowFinding> to, JsonElement from, string field, string source, ContextWindowKindEnum kind)
        {
            long? v = ApiJson.GetLongOrNull(from, field);
            if (v == null || v.Value < 1 || v.Value > Int32.MaxValue) return;
            to.Add(new ContextWindowFinding { Source = source, Kind = kind, Tokens = (int)v.Value });
        }
    }
}
