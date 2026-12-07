using System;
using WFAS.ToolsRegistry;
using WFAS.Update;

static class UnifiedPolicyTests
{
    static int count;
    static void Check(bool value, string label)
    {
        if (!value) throw new Exception("Unified policy: " + label);
        count++;
        Console.WriteLine("PASS unified: " + label);
    }

    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (ArgumentException) { Check(true, label); return; }
        throw new Exception("Expected rejection: " + label);
    }

    internal static void Run()
    {
        count = 0;
        var registry = new ToolRegistry(new[] {
            new ToolDefinition("PipeSpacing", ToolKind.Stable),
            new ToolDefinition("NetworkAnalysis", ToolKind.Experimental),
            new ToolDefinition("Update", ToolKind.Service),
            new ToolDefinition("OldCheck", ToolKind.Retired)
        });
        Check(registry.IsVisible("pipespacing", ToolMode.Work), "stable visible in work, case-insensitive ID");
        Check(!registry.IsVisible("PipeSpacing", ToolMode.Test), "exclusive work/test presentation");
        Check(registry.CanExecute("PipeSpacing", ToolMode.Test), "stable QAT independent of experimental readiness");
        Check(!registry.IsVisible("PipeSpacing", ToolMode.Work, true), "saved user visibility respected");
        Check(!registry.IsVisible("NetworkAnalysis", ToolMode.Work), "experimental hidden by default");
        Check(registry.IsVisible("NetworkAnalysis", ToolMode.Test), "explicit test presentation");
        Check(!registry.CanExecute("NetworkAnalysis", ToolMode.Test), "blocked until host ready");
        Check(registry.CanExecute("NetworkAnalysis", ToolMode.Test, true), "ready test command");
        Check(!registry.CanExecute("NetworkAnalysis", ToolMode.Work, true), "test flag cannot bypass work mode");
        Check(registry.IsVisible("Update", ToolMode.Work, true) &&
              registry.IsVisible("Update", ToolMode.Test) && registry.CanExecute("Update", ToolMode.Work),
              "service controls always reachable");
        Check(!registry.IsVisible("OldCheck", ToolMode.Test) &&
              !registry.CanExecute("OldCheck", ToolMode.Test, true), "retired command denied");
        Check(!registry.IsVisible("Unknown", ToolMode.Work) &&
              !registry.CanExecute("Unknown", ToolMode.Test, true), "unknown command fails closed");
        Check(!registry.CanExecute(null, ToolMode.Work), "null command denied");
        Check(!registry.CanExecute("Update", (ToolMode)99, true), "invalid mode denied");
        Reject(() => new ToolRegistry(new[] { new ToolDefinition("X", ToolKind.Stable),
              new ToolDefinition("x", ToolKind.Experimental) }), "duplicate ID denied");
        Reject(() => new ToolDefinition(" ", ToolKind.Stable), "blank ID denied");
        Reject(() => new ToolDefinition("X", (ToolKind)99), "invalid kind denied");
        var other = new ToolRegistry(new[] { new ToolDefinition("PipeSpacing", ToolKind.Experimental) });
        Check(!other.CanExecute("PipeSpacing", ToolMode.Work) && registry.CanExecute("PipeSpacing", ToolMode.Work),
              "independent product registries");
        string sha = new string('a', 40), otherSha = new string('b', 40);
        var years = new[] { 2024, 2025, 2026, 2027 };
        bool Allow(string source = "refs/heads/main", string build = null, string approved = null,
            int[] targets = null, bool approval = true, bool accepted = true, Channel channel = Channel.Stable)
            => PublicationSourcePolicy.Allows(source, sha, build ?? sha, approved ?? sha, targets ?? years,
                approval, accepted, channel);
        Check(Allow(), "accepted main build eligible for stable publication");
        Check(Allow(accepted: false, channel: Channel.Alpha), "explicit test prerelease from same main");
        Check(!Allow(source: "refs/heads/Alpha") && !Allow(source: "refs/heads/Stable") &&
              !Allow(source: "refs/heads/dev/unified-development-2.0"), "no alternate release branches");
        Check(!Allow(build: otherSha), "stale build rejected");
        Check(!Allow(approved: otherSha), "approval bound to exact source");
        Check(!Allow(targets: new[] { 2024, 2025, 2026 }), "missing target rejected");
        Check(!Allow(targets: new[] { 2024, 2024, 2025, 2026, 2027 }), "duplicate target rejected");
        Check(!Allow(approval: false), "no unattended publication");
        Check(!Allow(accepted: false), "stable requires live acceptance");
        Check(!Allow(channel: (Channel)99), "invalid release channel rejected");
        Check(!PublicationSourcePolicy.Allows("refs/heads/main", "bad", "bad", "bad", years, true, true, Channel.Stable),
              "invalid SHA rejected");
        Console.WriteLine("PASS " + count + " unified policy assertions; no Revit host or publication.");
    }
}
