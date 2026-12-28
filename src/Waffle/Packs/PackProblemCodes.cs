namespace Waffle.Packs
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <see cref="PackProblem"/>. They stay the same between versions, so a host can translate or handle them.
    /// </summary>
    public static class PackProblemCodes
    {
        /// <summary>
        /// There is no waffle-pack.json at the top of the pack.
        /// </summary>
        public const string ManifestMissing = "packManifestMissing";

        /// <summary>
        /// waffle-pack.json is larger than <c>limit</c> bytes.
        /// </summary>
        public const string ManifestTooLarge = "packManifestTooLarge";

        /// <summary>
        /// waffle-pack.json is not valid JSON.
        /// </summary>
        public const string NotJson = "packNotJson";

        /// <summary>
        /// waffle-pack.json contains text that is not valid Unicode.
        /// </summary>
        public const string NotUnicode = "packNotUnicode";

        /// <summary>
        /// The format version is not one that this version of Waffle reads.
        /// </summary>
        public const string SchemaVersion = "packSchemaVersion";

        /// <summary>
        /// A value is missing.
        /// </summary>
        public const string Required = "packRequired";

        /// <summary>
        /// A text is empty.
        /// </summary>
        public const string Blank = "packBlank";

        /// <summary>
        /// An entry has an empty name.
        /// </summary>
        public const string NameEmpty = "packNameEmpty";

        /// <summary>
        /// The format has no field <c>value</c>.
        /// </summary>
        public const string FieldUnknown = "packFieldUnknown";

        /// <summary>
        /// A field is given twice.
        /// </summary>
        public const string FieldTwice = "packFieldTwice";

        /// <summary>
        /// The value must be a group of fields.
        /// </summary>
        public const string NotObject = "packNotObject";

        /// <summary>
        /// The value must be a list.
        /// </summary>
        public const string NotList = "packNotList";

        /// <summary>
        /// The value must be text.
        /// </summary>
        public const string NotText = "packNotText";

        /// <summary>
        /// The value must be a whole number from <c>min</c> to <c>max</c>.
        /// </summary>
        public const string NotWholeNumber = "packNotWholeNumber";

        /// <summary>
        /// The value must be yes or no.
        /// </summary>
        public const string NotYesNo = "packNotYesNo";

        /// <summary>
        /// A list needs at least one entry.
        /// </summary>
        public const string ListEmpty = "packListEmpty";

        /// <summary>
        /// A list has more than <c>limit</c> entries.
        /// </summary>
        public const string ListTooLong = "packListTooLong";

        /// <summary>
        /// A text has more than <c>limit</c> characters.
        /// </summary>
        public const string TextTooLong = "packTextTooLong";

        /// <summary>
        /// An id needs 1 to 64 lowercase letters, digits and dashes.
        /// </summary>
        public const string IdInvalid = "packIdInvalid";

        /// <summary>
        /// A word may contain only letters, digits, dashes and underscores.
        /// </summary>
        public const string WordInvalid = "packWordInvalid";

        /// <summary>
        /// <c>value</c> is used twice.
        /// </summary>
        public const string UsedTwice = "packUsedTwice";

        /// <summary>
        /// <c>value</c> is no valid environment variable.
        /// </summary>
        public const string VariableInvalid = "packVariableInvalid";

        /// <summary>
        /// The task needs the program <c>value</c>, which the pack does not list.
        /// </summary>
        public const string ToolUnknown = "packToolUnknown";

        /// <summary>
        /// The verdict <c>value</c> is not among those of the pack.
        /// </summary>
        public const string VerdictUnknown = "packVerdictUnknown";

        /// <summary>
        /// There is no such kind of check.
        /// </summary>
        public const string CheckerUnknown = "packCheckerUnknown";

        /// <summary>
        /// The program <c>value</c> is neither a name nor a path inside the workspace.
        /// </summary>
        public const string ProgramPath = "packProgramPath";

        /// <summary>
        /// A value contains a zero character.
        /// </summary>
        public const string ZeroCharacter = "packZeroCharacter";

        /// <summary>
        /// The path <c>value</c> is not a plain relative path inside the pack or workspace.
        /// </summary>
        public const string PathUnsafe = "packPathUnsafe";

        /// <summary>
        /// There is no file <c>value</c> in the pack.
        /// </summary>
        public const string FileMissing = "packFileMissing";

        /// <summary>
        /// There is no folder <c>value</c> with files in the pack.
        /// </summary>
        public const string FolderMissing = "packFolderMissing";

        /// <summary>
        /// The file <c>value</c> is not UTF-8 text.
        /// </summary>
        public const string FileNotText = "packFileNotText";

        /// <summary>
        /// The good solution has neither files nor an answer.
        /// </summary>
        public const string ReferenceEmpty = "packReferenceEmpty";

        /// <summary>
        /// The file <c>value</c>, which gets a mistake, is neither among the files of the task nor in the good solution.
        /// </summary>
        public const string ChangedFileMissing = "packChangedFileMissing";

        /// <summary>
        /// The text that a mistake replaces is not in <c>file</c>.
        /// </summary>
        public const string TextMissing = "packTextMissing";

        /// <summary>
        /// A mistake replaces a text with the same text.
        /// </summary>
        public const string SameText = "packSameText";

        /// <summary>
        /// A finding has no phrase that shows it.
        /// </summary>
        public const string NoPhrases = "packNoPhrases";

        /// <summary>
        /// The check expects neither a finding nor a verdict, so every answer would pass.
        /// </summary>
        public const string PassesAlways = "packPassesAlways";

        /// <summary>
        /// The answer must name more findings than the <c>max</c> that are listed.
        /// </summary>
        public const string TooManyNeeded = "packTooManyNeeded";

        /// <summary>
        /// The word before the verdict has no effect, because the host reads the verdict.
        /// </summary>
        public const string VerdictTagUnused = "packVerdictTagUnused";

        /// <summary>
        /// The form of the answer is given both in the pack and by name.
        /// </summary>
        public const string AnswerFormTwice = "packAnswerFormTwice";

        /// <summary>
        /// The form of the answer has a value that the format does not allow.
        /// </summary>
        public const string AnswerFormInvalid = "packAnswerFormInvalid";

        /// <summary>
        /// The form of the answer uses the rule <c>value</c>, which Waffle does not check.
        /// </summary>
        public const string AnswerKeywordUnknown = "packAnswerKeywordUnknown";

        /// <summary>
        /// A file or folder cannot be read.
        /// </summary>
        public const string FileUnreadable = "packFileUnreadable";

        /// <summary>
        /// A pack may not contain links.
        /// </summary>
        public const string Link = "packLink";

        /// <summary>
        /// The folder has a reserved name.
        /// </summary>
        public const string ReservedName = "packReservedName";

        /// <summary>
        /// Folders are nested deeper than <c>limit</c>.
        /// </summary>
        public const string TooDeep = "packTooDeep";

        /// <summary>
        /// A file has more than <c>limit</c> bytes.
        /// </summary>
        public const string FileTooLarge = "packFileTooLarge";

        /// <summary>
        /// The pack has too many files or bytes.
        /// </summary>
        public const string PackTooLarge = "packPackTooLarge";

        /// <summary>
        /// The path differs from <c>other</c> only in case.
        /// </summary>
        public const string CaseConflict = "packCaseConflict";

        /// <summary>
        /// Running the pack showed that a task or a check does not work as it should.
        /// </summary>
        public const string NotProven = "packNotProven";

        /// <summary>
        /// There are <c>count</c> more problems.
        /// </summary>
        public const string More = "packMore";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            ManifestMissing, ManifestTooLarge, NotJson, NotUnicode, SchemaVersion, Required, Blank, NameEmpty,
            FieldUnknown, FieldTwice, NotObject, NotList, NotText, NotWholeNumber, NotYesNo, ListEmpty,
            ListTooLong, TextTooLong, IdInvalid, WordInvalid, UsedTwice, VariableInvalid, ToolUnknown, VerdictUnknown,
            CheckerUnknown, ProgramPath, ZeroCharacter, PathUnsafe, FileMissing, FolderMissing, FileNotText, ReferenceEmpty,
            ChangedFileMissing, TextMissing, SameText, NoPhrases, PassesAlways, TooManyNeeded, VerdictTagUnused, AnswerFormTwice,
            AnswerFormInvalid, AnswerKeywordUnknown, FileUnreadable, Link, ReservedName, TooDeep, FileTooLarge, PackTooLarge,
            CaseConflict, NotProven, More
        }.AsReadOnly();
    }
}
