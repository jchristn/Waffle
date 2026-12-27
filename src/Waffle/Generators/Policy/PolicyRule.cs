namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One rule of a service desk as the prompt shows it, and the words that show that an answer names it.
    /// </summary>
    internal sealed class PolicyRule
    {
        private string _Id = "";
        private string _Title = "";
        private string _Text = "";
        private PolicyRequestEnum _Request = PolicyRequestEnum.Any;
        private List<string> _Keywords = new List<string>();

        internal string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotBlank(value); }
        }

        internal string Title
        {
            get { return _Title; }
            set { _Title = Guard.NotBlank(value); }
        }

        internal string Text
        {
            get { return _Text; }
            set { _Text = Guard.NotBlank(value); }
        }

        // The request that the rule is about.
        internal PolicyRequestEnum Request
        {
            get { return _Request; }
            set { _Request = Guard.Defined(value); }
        }

        // True when the rule can forbid a request, so that a stored fact decides between trap and control.
        internal bool Forbids { get; set; } = false;

        // Words for the reason behind the rule, for an answer that gives neither its number nor its title.
        internal List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = Guard.NoNulls(value); }
        }
    }
}
