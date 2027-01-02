namespace Waffle.Generators.Code.Types
{
    using System.Collections.Generic;

    /// <summary>
    /// The blocks of the code.types tests for each language. A trait that can stop a program has a version that does and at
    /// least one that does not. Thread safe (immutable).
    /// </summary>
    internal static class TypeBlocks
    {
        internal static IReadOnlyList<TypeBlock> CSharp { get; } = new List<TypeBlock>
        {
            new TypeBlock("value copy", "Size $v$ = new Size { Width = $a$ };\nSize $w$ = $v$;\n$w$.Width = $b$;\ntotal += $v$.Width;", (a, b, c) => a),
            new TypeBlock("reference", "Box $v$ = new Box { Width = $a$ };\nBox $w$ = $v$;\n$w$.Width = $b$;\ntotal += $v$.Width;", (a, b, c) => b),
            new TypeBlock("list reference", "List<int> $v$ = new List<int> { $a$, $b$ };\nList<int> $w$ = $v$;\n$w$.Add($c$);\ntotal += $v$.Count;", (a, b, c) => 3),
            new TypeBlock("list copy", "List<int> $v$ = new List<int> { $a$, $b$ };\nList<int> $w$ = new List<int>($v$);\n$w$[0] = $c$;\ntotal += $v$[0];", (a, b, c) => a),
            new TypeBlock("null comparison", "int? $v$ = null;\nif ($v$ < $a$) total += $b$;\nelse total += $c$;", (a, b, c) => c),
            new TypeBlock("nullable value", "int? $v$ = null;\nint? $w$ = $v$ + $a$;\ntotal += $w$.Value;", 2),
            new TypeBlock("nullable value", "int? $v$ = null;\nint? $w$ = $v$ + $a$;\ntotal += $w$ ?? $b$;", (a, b, c) => b),
            new TypeBlock("nullable value", "int? $v$ = $a$;\nint? $w$ = $v$ + $b$;\ntotal += $w$.Value;", (a, b, c) => a + b),
            new TypeBlock("first or default", "List<Box> $v$ = new List<Box> { new Box { Width = $a$ } };\nBox $w$ = $v$.FirstOrDefault(x => x.Width > 50);\ntotal += $w$.Width;", 2),
            new TypeBlock("first or default", "List<int> $v$ = new List<int> { $a$, $b$ };\nint $w$ = $v$.FirstOrDefault(x => x > 50);\ntotal += $w$ + $c$;", (a, b, c) => c),
            new TypeBlock("first or default", "List<Size> $v$ = new List<Size> { new Size { Width = $a$ } };\nSize $w$ = $v$.FirstOrDefault(x => x.Width > 50);\ntotal += $w$.Width + $b$;", (a, b, c) => b),
            new TypeBlock("dictionary", "Dictionary<string, int> $v$ = new Dictionary<string, int> { [\"red\"] = $a$ };\ntotal += $v$[\"blue\"];", 1),
            new TypeBlock("dictionary", "Dictionary<string, int> $v$ = new Dictionary<string, int> { [\"red\"] = $a$ };\n$v$.TryGetValue(\"blue\", out int $w$);\ntotal += $w$ + $b$;", (a, b, c) => b),
            new TypeBlock("dictionary", "Dictionary<string, int> $v$ = new Dictionary<string, int> { [\"red\"] = $a$ };\n$v$[\"blue\"] = $b$;\ntotal += $v$[\"blue\"] + $v$.Count;", (a, b, c) => b + 2),
            new TypeBlock("array of objects", "Box[] $v$ = new Box[$a$];\ntotal += $v$.Length;\ntotal += $v$[1].Width;", 2),
            new TypeBlock("array of objects", "Size[] $v$ = new Size[$a$];\ntotal += $v$.Length;\ntotal += $v$[1].Width;", (a, b, c) => a),
            new TypeBlock("null text", "string $v$ = null;\nstring $w$ = $v$ + \"abc\";\ntotal += $w$.Length;\ntotal += $v$.Length;", 3),
            new TypeBlock("null text", "string $v$ = null;\nstring $w$ = $v$ + \"abc\";\ntotal += $w$.Length + ($v$?.Length ?? $a$);", (a, b, c) => 3 + a),
            new TypeBlock("unboxing", "object $v$ = $a$;\nlong $w$ = (long)$v$;\ntotal += (int)$w$;", 1),
            new TypeBlock("unboxing", "object $v$ = $a$;\nlong $w$ = (int)$v$;\ntotal += (int)$w$;", (a, b, c) => a),
            new TypeBlock("cast", "object $v$ = new Box { Width = $a$ };\nstring $w$ = $v$ as string;\ntotal += $w$.Length;", 2),
            new TypeBlock("cast", "object $v$ = new Box { Width = $a$ };\nint $w$ = $v$ is string text$v$ ? text$v$.Length : $b$;\ntotal += $w$;", (a, b, c) => b)
        };

        internal static IReadOnlyList<TypeBlock> Go { get; } = new List<TypeBlock>
        {
            new TypeBlock("array copy", "$v$ := [3]int{$a$, $b$, $c$}\n$w$ := $v$\n$w$[0] = 50\ntotal += $v$[0]", (a, b, c) => a),
            new TypeBlock("slice reference", "$v$ := []int{$a$, $b$, $c$}\n$w$ := $v$\n$w$[0] = 50\ntotal += $v$[0]", (a, b, c) => 50),
            new TypeBlock("struct copy", "$v$ := Box{Width: $a$}\n$w$ := $v$\n$w$.Width = $b$\ntotal += $v$.Width", (a, b, c) => a),
            new TypeBlock("struct pointer", "$v$ := Box{Width: $a$}\n$w$ := &$v$\n$w$.Width = $b$\ntotal += $v$.Width", (a, b, c) => b),
            new TypeBlock("append in place", "$v$ := []int{$a$, $b$, $c$}\n$w$ := append($v$[:1], 40)\ntotal += $v$[1] + len($w$)", (a, b, c) => 42),
            new TypeBlock("append with a copy", "$v$ := []int{$a$, $b$, $c$}\n$w$ := append($v$[:1:1], 40)\ntotal += $v$[1] + len($w$)", (a, b, c) => b + 2),
            new TypeBlock("range copy", "$v$ := []Box{{Width: $a$}, {Width: $b$}}\nfor _, $w$ := range $v$ {\n\t$w$.Width = 30\n}\ntotal += $v$[1].Width", (a, b, c) => b),
            new TypeBlock("range pointer", "$v$ := []*Box{{Width: $a$}, {Width: $b$}}\nfor _, $w$ := range $v$ {\n\t$w$.Width = 30\n}\ntotal += $v$[1].Width", (a, b, c) => 30),
            new TypeBlock("nil in an interface", "var $v$ *Box\nvar $w$ any = $v$\nif $w$ == nil {\n\ttotal += $a$\n} else {\n\ttotal += $b$\n}", (a, b, c) => b),
            new TypeBlock("nil map", "var $v$ map[string]int\ntotal += $v$[\"red\"] + $a$\n$v$[\"red\"] = $b$\ntotal += $v$[\"red\"]", 2),
            new TypeBlock("nil map", "var $v$ map[string]int\n$w$, found$v$ := $v$[\"red\"]\nif !found$v$ {\n\t$w$ = $a$\n}\ntotal += $w$ + len($v$)", (a, b, c) => a),
            new TypeBlock("nil map", "$v$ := map[string]int{}\ntotal += $v$[\"red\"] + $a$\n$v$[\"red\"] = $b$\ntotal += $v$[\"red\"]", (a, b, c) => a + b),
            new TypeBlock("nil slice", "var $v$ []int\n$v$ = append($v$, $a$)\ntotal += $v$[0]\ntotal += $v$[1]", 3),
            new TypeBlock("nil slice", "var $v$ []int\n$v$ = append($v$, $a$, $b$)\ntotal += $v$[1]", (a, b, c) => b),
            new TypeBlock("map of pointers", "$v$ := map[string]*Box{\"red\": {Width: $a$}}\n$w$ := $v$[\"blue\"]\ntotal += $w$.Width", 2),
            new TypeBlock("map of pointers", "$v$ := map[string]Box{\"red\": {Width: $a$}}\n$w$ := $v$[\"blue\"]\ntotal += $w$.Width + $b$", (a, b, c) => b),
            new TypeBlock("type assertion", "var $v$ any = $a$\n$w$ := $v$.(int64)\ntotal += int($w$)", 1),
            new TypeBlock("type assertion", "var $v$ any = $a$\n$w$, _ := $v$.(int64)\ntotal += int($w$) + $b$", (a, b, c) => b),
            new TypeBlock("type assertion", "var $v$ any = $a$\n$w$ := $v$.(int)\ntotal += $w$", (a, b, c) => a),
            new TypeBlock("pointer in a struct", "$v$ := Crate{Count: $a$}\ntotal += $v$.Count\ntotal += $v$.Inner.Width", 2),
            new TypeBlock("pointer in a struct", "$v$ := Crate{Count: $a$, Inner: &Box{}}\ntotal += $v$.Count\ntotal += $v$.Inner.Width", (a, b, c) => a)
        };

        internal static IReadOnlyList<TypeBlock> TypeScript { get; } = new List<TypeBlock>
        {
            new TypeBlock("reference", "const $v$: Box = { width: $a$ };\nconst $w$ = $v$;\n$w$.width = $b$;\ntotal += $v$.width;", (a, b, c) => b),
            new TypeBlock("spread copy", "const $v$: Box = { width: $a$ };\nconst $w$ = { ...$v$ };\n$w$.width = $b$;\ntotal += $v$.width;", (a, b, c) => a),
            new TypeBlock("shallow copy", "const $v$: Crate = { count: $a$, inner: { width: $b$ } };\nconst $w$ = { ...$v$ };\n$w$.inner!.width = $c$;\ntotal += $v$.inner!.width;", (a, b, c) => c),
            new TypeBlock("copy of an array", "const $v$: Box[] = [{ width: $a$ }, { width: $b$ }];\nconst $w$ = [...$v$];\n$w$[0] = { width: $c$ };\n$w$[1].width = 40;\ntotal += $v$[0].width + $v$[1].width;", (a, b, c) => a + 40),
            new TypeBlock("or with zero", "const $v$: number | null = 0;\ntotal += $v$ || $a$;", (a, b, c) => a),
            new TypeBlock("nullish with zero", "const $v$: number | null = 0;\ntotal += ($v$ ?? $a$) + $b$;", (a, b, c) => b),
            new TypeBlock("default for null", "const $v$ = (x: number | null = $a$) => x ?? $b$;\ntotal += $v$(null);", (a, b, c) => b),
            new TypeBlock("default for undefined", "const $v$ = (x: number | null = $a$) => x ?? $b$;\ntotal += $v$(undefined);", (a, b, c) => a),
            new TypeBlock("find", "const $v$: Box[] = [{ width: $a$ }, { width: $b$ }];\nconst $w$ = $v$.find(x => x.width > 50)!;\ntotal += $w$.width;", 2),
            new TypeBlock("find", "const $v$: Box[] = [{ width: $a$ }, { width: $b$ }];\nconst $w$ = $v$.find(x => x.width > 50);\ntotal += $w$?.width ?? $c$;", (a, b, c) => c),
            new TypeBlock("filter", "const $v$: Box[] = [{ width: $a$ }, { width: $b$ }];\nconst $w$ = $v$.filter(x => x.width > 50);\ntotal += $w$.length;\ntotal += $w$[0].width;", 3),
            new TypeBlock("filter", "const $v$: Box[] = [{ width: $a$ }, { width: $b$ }];\nconst $w$ = $v$.filter(x => x.width > 50);\ntotal += $w$.length + $c$;", (a, b, c) => c),
            new TypeBlock("map", "const $v$ = new Map<string, Box>([[\"red\", { width: $a$ }]]);\ntotal += $v$.size;\ntotal += $v$.get(\"blue\")!.width;", 2),
            new TypeBlock("map", "const $v$ = new Map<string, Box>([[\"red\", { width: $a$ }]]);\ntotal += $v$.size;\ntotal += $v$.get(\"red\")!.width;", (a, b, c) => a + 1),
            new TypeBlock("parsed JSON", "const $v$ = JSON.parse('{\"count\": $a$}') as Crate;\ntotal += $v$.count;\ntotal += $v$.inner!.width;", 2),
            new TypeBlock("parsed JSON", "const $v$ = JSON.parse('{\"count\": $a$, \"inner\": {\"width\": $b$}}') as Crate;\ntotal += $v$.count;\ntotal += $v$.inner!.width;", (a, b, c) => a + b),
            new TypeBlock("assertion", "const $v$ = \"$a$\" as unknown as number;\ntotal += Number($v$);\ntotal += Number($v$.toFixed(0));", 2),
            new TypeBlock("assertion", "const $v$ = \"$a$\" as unknown as number;\ntotal += Number($v$);\ntotal += Number($v$.toString().length);", (a, b, c) => a + 1),
            new TypeBlock("optional property", "const $v$: Crate = { count: $a$ };\nconst $w$ = $v$.inner as Box;\ntotal += $w$.width;", 2),
            new TypeBlock("optional property", "const $v$: Crate = { count: $a$ };\nconst $w$ = $v$.inner?.width;\ntotal += $w$ ?? $v$.count;", (a, b, c) => a)
        };
    }
}
