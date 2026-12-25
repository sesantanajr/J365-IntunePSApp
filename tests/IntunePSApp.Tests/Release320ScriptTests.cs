using System;
using System.Linq;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the script check reads code and not comments, and a signature without a timestamp is said.</summary>
public class Release320ScriptTests
{
    private static string[] Rules(string script) => SecurityAuditor.AuditScriptText(script).Findings.Select(f => f.RuleId + ":" + f.Line).ToArray();

    [Fact]
    public void A_comment_is_not_code_for_the_script_check()
    {
        // The help at the top of a script, and a note at the end of a line, say what the script does not do.
        const string script = "<#\n.SYNOPSIS\n  Replaces Invoke-Expression of the old script.\n.EXAMPLE\n  iex $text\n#>\n" +
            "Get-Item 'C:\\Contoso'   # never iex here\nWrite-Output <# HKCU:\\Software #> 'ready'\n$a = 'b'# iex\nif ($a) { }# iex\n";
        Assert.Empty(Rules(script));
    }

    [Fact]
    public void What_only_looks_like_a_comment_is_still_checked()
    {
        // The line of the finding is the one of the script, after a comment of several lines.
        Assert.Equal(new[] { "J365-SEC001:4" }, Rules("<# one\ntwo #>\n$a = 1\niex $text"));
        // "#" and "<#" inside a text, and a "#" in the middle of a word, begin no comment.
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output 'a # b'; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output \"a <# b\"; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output a#b; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output `# ; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output a` #b; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output a<#b; iex $text; 'c#>'"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output \"a $( \"b # c\" ) d\"; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("Write-Output \u2018a # b\u2019; iex $text"));
        Assert.Equal(new[] { "J365-SEC001:4" }, Rules("$t = @'\n# a text\n'@\niex $t"));
        // Text is checked too: a key of the user in a string is what the rule looks for.
        Assert.Equal(new[] { "J365-SEC006:1" }, Rules("Set-ItemProperty -Path 'HKCU:\\Software\\Contoso' -Name A -Value 1"));
        // A comment nobody closed hides nothing.
        Assert.Contains("J365-SEC001:2", Rules("<# open\niex $text"));
    }

    [Fact]
    public void Code_inside_a_text_and_a_number_sign_in_a_name_hide_nothing()
    {
        // ${#name#} is a variable (Pester has them), and the word between the braces is a name.
        Assert.Equal(new[] { "J365-SEC001:1" }, Rules("${#A#} = 1; iex $text"));
        Assert.False(PowerShellValidator.HasExit("if (${exit}) { 1 }"));
        Assert.True(PowerShellValidator.HasExit("if (${a}) { exit 1 }"));
        // A here-string may hold $( ) with another here-string (PowerShellGet does it): the first "@ does not end it.
        const string nested = "$t = @\"\n$(if ($a) {\n@\"\nit's \"one\"\n\"@\n})\n# a text\n\"@\n";
        Assert.Equal(new[] { "J365-SEC001:9" }, Rules(nested + "Write-Output \"a # b\"; iex $t"));
        Assert.Empty(Rules(nested + "Get-Item $t   # never iex"));
        // PowerShell ends the $( ) of a text where its parentheses are balanced, whatever quote it has inside.
        Assert.Equal(new[] { "J365-SEC001:2" }, Rules("$t = \"$( 1 # it's\n)\"; iex $t"));
        Assert.Empty(Rules("$t = \"$( 1 # it's\n)\"; Get-Item $t   # never iex"));
        Assert.Empty(Rules("$t = \"$( '\"' )\"; Get-Item $t   # never iex"));
        // What does not end hides nothing either.
        Assert.Contains("J365-SEC001:2", Rules("$t = \"$( 1\niex $t"));
        Assert.Contains("J365-SEC001:3", Rules("$t = @\"\n$( 1\niex $t"));
    }

    // A comment glued to an expression has no space before it: its brace blocked the package, and its quote hid the "exit" below.
    [Fact]
    public void A_comment_glued_to_an_expression_is_a_comment()
    {
        Assert.Null(PowerShellValidator.QuickCheck("$x = $list[0]#{ old"));
        Assert.True(PowerShellValidator.HasExit("$x = $list[0]# it's old\nexit 1"));
        Assert.Empty(Rules("$x = $list[0]# iex $text"));
        // In a word of a command it is a character like the others.
        Assert.NotNull(PowerShellValidator.QuickCheck("Get-Item $path#1 | ForEach-Object {"));
        Assert.True(PowerShellValidator.HasExit("Copy-Item $path#1 $to; exit 1"));
    }

    /// <summary>One "#" each. Whether it begins a comment depends on what comes before it: the tokenizer of Windows PowerShell answers.</summary>
    private static readonly string[] Signs =
    {
        "$x = $list[0]#c", "$x = 5#c", "$x#c", "$x.y#c", "a#c", "Get-Item a#c", "Get-Item a #c", "$x = 1+#c", "$x = $a -eq#c", "\"a\"#c", "'a'#c", "foo[0]#c",
        "Write-Output a[0]#c", "$a = @{a=1}#c", "$x = $y.Count#c", "1kb#c", "1.5#c", "0x1F#c", "$x = a#c", "$x=a#c", "$x=$a#c", "$x++#c", "$x = !#c", "$x =#c", "$x=#c", "1..2#c",
        "[int]#c", "[int]$x = 5#c", "$x -join#c", "$x::y#c", "${a}#c", "$env:TEMP#c", "cmd /c a#c", "cmd /c $a#c", "cmd /c $a[0]#c", "cmd /c \"a\"#c", "cmd /c a=5#c", "cmd -a:5#c",
        "cmd -a#c", "cmd 5#c", "cmd @a#c", "cmd $a.b#c", "cmd $a.b.c#c", "cmd a.b#c", "cmd a,b#c", "cmd -a:$b#c", "$($a)#c", "@(1)#c", "if ($a) {}#c", "$x *= 2#c", "$x = $a%#c", "$x = $a -f#c",
        "$x = $a.b()#c", "$x.y($z)#c", "$x[0].y#c", "return $x#c", "return a#c", "throw 'a'#c", "exit 1#c", "& $exe a#c", "& $exe $a#c", "& $exe $a.b#c", ". $x a#c", ".\\a.exe b#c",
        "cmd (1) a#c", "cmd (1)#c", "cmd { $x } a#c", "cmd { $x#c\n}", "$a | Select-Object b#c", "$a | ForEach-Object { $_#c\n}", "$a | % { cmd b#c\n}", "-not $a#c", "!$a#c", "+1#c", ".5#c",
        "cmd a `\n $b#c", "cmd a `\r\n $b#c", "cmd a\n$b#c", "$x = @(\n'a'#c\n'b'\n)", "$h = @{\n a = 1#c\n}", "$h = @{a=1#c\n}", "$h = @{ a = cmd b#c\n}", "$h = @{ a = $b; c = $d#c\n}",
        "if ($a) { cmd b#c\n}", "if ($a -eq 1) { $b#c\n}", "if ($a#c\n) { }", "param([int]$x = 5#c\n)", "foreach ($i in $list#c\n) { }", "foreach ($i in $list) { cmd a#c\n}",
        "$x = if ($a) { 1 } else { 2 }#c", "$x = foo $y#c", "$x = foo; $y#c", "$x = (foo a#c\n)", "$x = ($y#c\n)", "function foo($a) { $a#c\n}", "$x = 'a' + 'b'#c", "$x -like 'a*'#c", "cmd $x; $y#c", "cmd $(foo a#c\n)",
    };

    [Fact]
    public void A_comment_begins_where_PowerShell_says()
    {
        string answers = Ps.Run("foreach ($c in @(" + string.Join(", ", Signs.Select(c => "'" + c.Replace("'", "''") + "'")) + """
)) { $t = $null; $e = $null; $null = [System.Management.Automation.Language.Parser]::ParseInput($c, [ref]$t, [ref]$e); [string]@($t | Where-Object { $_.Kind -eq 'Comment' }).Count }
""");
        var comments = answers.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(Signs.Length, comments.Length);
        Assert.Equal(Array.Empty<string>(), Signs.Where((c, i) => (PowerShellValidator.WithoutComments(c) != c) != (comments[i] != "0")).Select(c => c.Replace("\r", "\\r").Replace("\n", "\\n")));
    }

    [Fact]
    public void A_signature_without_the_timestamp_that_was_asked_for_is_told()
    {
        var signed = PackageSigner.ReadResult("VERBOSE: x\r\nOK:CN=Contoso IT", 0);
        Assert.True(signed.Ok);
        Assert.Equal("CN=Contoso IT", signed.Signer);
        Assert.Null(signed.ValidUntil);

        signed = PackageSigner.ReadResult("OK-NO-TIMESTAMP:2027-03-01:CN=Contoso IT", 0);
        Assert.True(signed.Ok);
        Assert.Equal("CN=Contoso IT", signed.Signer);
        Assert.Equal(new DateTime(2027, 3, 1), signed.ValidUntil);

        signed = PackageSigner.ReadResult("FAIL:NotTrusted The certificate is blocked", 0);
        Assert.False(signed.Ok);
        Assert.Equal("NotTrusted The certificate is blocked", signed.Error);
        Assert.False(PackageSigner.ReadResult("", 5).Ok);
        Assert.Contains("5", PackageSigner.ReadResult("", 5).Error);

        // Without a server in Settings nobody asked for a timestamp: nothing to tell.
        Assert.Contains("if ($tsa -and -not $done)", PackageSigner.SignCommand);
        Ps.AssertParses(PackageSigner.SignCommand);
    }

    [Fact]
    public void The_warning_says_until_when_the_scripts_are_accepted() => Lang.With("en", () =>
    {
        string text = PackageBuilder.SignatureWarning(new[]
        {
            ("Invoke-AppDeployToolkit.ps1", new PackageSigner.Result(true, "CN=Contoso IT", "", new DateTime(2027, 3, 1))),
            ("Detection_App.ps1", new PackageSigner.Result(true, "CN=Contoso IT", "", null)),
        }, "http://timestamp.contoso.test");
        Assert.Contains("Invoke-AppDeployToolkit.ps1", text);
        Assert.DoesNotContain("Detection_App.ps1", text);
        Assert.Contains("http://timestamp.contoso.test", text);
        Assert.Contains("2027", text);
        Assert.Null(PackageBuilder.SignatureWarning(new[] { ("Detection_App.ps1", new PackageSigner.Result(true, "CN=Contoso IT", "", null)) }, "http://timestamp.contoso.test"));
    });
}
