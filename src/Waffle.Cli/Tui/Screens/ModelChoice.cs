namespace Waffle.Cli.Tui.Screens
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// One model offered for evaluation: a saved subject, a model discovered at an endpoint, or a typed one.
    /// </summary>
    public class ModelChoice
    {
        private SubjectSpec _Spec = new SubjectSpec();
        private string _Source = "typed";
        private string _Name = "";

        /// <summary>
        /// The subject. Never holds a key value, only a key variable name.
        /// Not null.
        /// </summary>
        public SubjectSpec Spec
        {
            get { return _Spec; }
            set { _Spec = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Where the model came from: "saved", "discovered" or "typed".
        /// Not null.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Saved subject name, or empty.
        /// Not null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Identity: access, provider, endpoint and model.
        /// </summary>
        public string Key
        {
            get { return KeyOf(Spec); }
        }

        /// <summary>
        /// Short text for lists, for example "gemma3:4b  openai http://127.0.0.1:11434/v1  saved: local".
        /// </summary>
        /// <returns>Text.</returns>
        public string Describe()
        {
            string where = Spec.Access == "api"
                ? Spec.Provider + (String.IsNullOrWhiteSpace(Spec.Endpoint) ? "" : " " + Spec.Endpoint)
                : Spec.Access + " " + (Spec.Harness ?? Spec.Command ?? "");
            return Spec.Model + "  " + where.Trim() + "  " + (Source == "saved" && Name.Length > 0 ? "saved: " + Name : Source);
        }

        /// <summary>
        /// Identity of a spec: access, provider, endpoint and model.
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <returns>Key.</returns>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        public static string KeyOf(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            return spec.Access + "|" + spec.Provider + "|" + (spec.Endpoint ?? "").Trim().TrimEnd('/') + "|" + spec.Model.Trim() + "|" + (spec.Harness ?? "") + "|" + (spec.Command ?? "");
        }
    }
}
