using System.Text.RegularExpressions;
using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class DraftReleaseWorkflowTests
{
    private static string ReadWorkflow(string name) =>
        File.ReadAllText(Path.Combine(RepoFiles.Root(), ".github", "workflows", name)).Replace("\r\n", "\n");

    [Fact]
    public void Main_release_job_creates_only_a_draft_after_all_gates()
    {
        var workflow = ReadWorkflow("build-windows.yml");
        var start = workflow.IndexOf("\n  release:\n", StringComparison.Ordinal);
        Assert.True(start >= 0, "release job is missing");
        var release = workflow[start..];

        Assert.Contains("needs: [build, test]", release);
        var draft = release.IndexOf("gh release create", StringComparison.Ordinal);
        Assert.True(draft >= 0);
        var command = release[draft..];
        var end = command.IndexOf("if ($LASTEXITCODE", StringComparison.Ordinal);
        Assert.True(end >= 0);
        command = command[..end];
        Assert.Contains("--draft", command);
        Assert.Contains("--latest=false", command);
        Assert.Single(Regex.Matches(workflow, @"gh release create"));

        Assert.True(release.IndexOf("Verify every published PE is signed", StringComparison.Ordinal) is var sig && sig >= 0 && sig < draft);
        Assert.True(workflow.IndexOf("- name: Installer smoke test", StringComparison.Ordinal) < start);
        Assert.True(workflow.IndexOf("- name: Require every test to pass (none skipped)", StringComparison.Ordinal) < start);

        Assert.DoesNotMatch(@"gh release (upload|edit|delete|delete-asset)\b", workflow);
        Assert.DoesNotContain("--draft=false", workflow);
        Assert.DoesNotMatch(@"releases/(latest|\d+)[^\n]*(-X|--method)", workflow);
        Assert.Contains("retention-days: 1", workflow);
        Assert.Contains("Delete build artifact", release);
    }

    [Fact]
    public void Publish_workflow_is_manual_and_reuses_the_draft_files()
    {
        var publish = ReadWorkflow("publish-release.yml");
        Assert.Contains("workflow_dispatch:", publish);
        Assert.DoesNotMatch(@"(?m)^  (push|pull_request|schedule|release):", publish);
        Assert.Contains("version:", publish);
        Assert.DoesNotMatch(@"dotnet (build|publish)|signtool|artifact-signing-action|Build-Installer", publish);

        var download = publish.IndexOf("gh release download", StringComparison.Ordinal);
        var verify = publish.IndexOf("failed its SHA-256 check", StringComparison.Ordinal);
        var makePublic = publish.IndexOf("draft=false", StringComparison.Ordinal);
        var updateLatest = publish.IndexOf("gh release upload latest", StringComparison.Ordinal);
        Assert.True(download >= 0 && verify > download && makePublic > verify && updateLatest > makePublic);
        Assert.Empty(ReleaseAssets.NamingViolations(publish));
    }

    [Fact]
    public void Publish_and_draft_steps_are_fail_closed()
    {
        var workflow = ReadWorkflow("build-windows.yml");
        var release = workflow[workflow.IndexOf("\n  release:\n", StringComparison.Ordinal)..];
        Assert.DoesNotContain("upload latest", workflow);
        Assert.DoesNotContain("gh api -X PATCH", workflow);
        Assert.DoesNotContain("gh api --method", workflow);
        Assert.Contains("already exists; not creating another release.", release);
        Assert.Contains("draft $tag SHA-256", release);

        var publish = ReadWorkflow("publish-release.yml");
        var makePublic = publish.IndexOf("draft=false", StringComparison.Ordinal);
        Assert.True(makePublic >= 0);
        foreach (var message in new[]
        {
            "has missing or unexpected assets; not publishing.",
            "is missing; not publishing.",
            "failed its SHA-256 check; not publishing.",
            "failed its SHA-256 check against GitHub's stored digest; not publishing."
        })
        {
            var index = publish.IndexOf(message, StringComparison.Ordinal);
            Assert.True(index >= 0 && index < makePublic, message);
        }
        var firstWrite = Regex.Match(publish, @"gh (api -X|release (upload|edit|delete|delete-asset|create))\b");
        Assert.True(firstWrite.Success);
        var publishStep = publish.IndexOf("- name: Publish draft release", StringComparison.Ordinal);
        Assert.True(publishStep >= 0 && firstWrite.Index > publishStep);
        Assert.DoesNotContain("always()", publish);
        Assert.DoesNotContain("continue-on-error", publish);
        Assert.DoesNotContain("failure()", publish);
    }

    [Fact]
    public void Publish_requires_approved_hashes_and_only_marks_rolling_release_latest_after_uploads()
    {
        var publish = ReadWorkflow("publish-release.yml");
        var firstWrite = publish.IndexOf("gh api -X PATCH", StringComparison.Ordinal);
        Assert.True(firstWrite >= 0);

        foreach (var pair in new[]
        {
            ("installer_sha256", "APPROVED_INSTALLER_SHA256"),
            ("installer_checksum_sha256", "APPROVED_INSTALLER_CHECKSUM_SHA256"),
            ("portable_sha256", "APPROVED_PORTABLE_SHA256"),
            ("portable_checksum_sha256", "APPROVED_PORTABLE_CHECKSUM_SHA256")
        })
        {
            Assert.Matches(@"\n      " + pair.Item1 + ":\n        description: [^\n]+\n        required: true\n        type: string\n", publish);
            Assert.Contains(pair.Item2 + ": ${{ " + "inputs." + pair.Item1 + " }}", publish);
            var uses = publish.IndexOf("$env:" + pair.Item2, StringComparison.Ordinal);
            Assert.True(uses >= 0 && uses < firstWrite, pair.Item2);
        }

        Assert.Contains("Approved SHA-256 input", publish);
        var initial = publish.IndexOf("does not match the approved SHA-256", StringComparison.Ordinal);
        var publishStep = publish.IndexOf("- name: Publish draft release", StringComparison.Ordinal);
        Assert.True(initial >= 0 && initial < publishStep);
        var finalCheck = publish.IndexOf("does not match the approved SHA-256", publishStep, StringComparison.Ordinal);
        Assert.True(finalCheck > publishStep && finalCheck < firstWrite);

        const string publishDraft = "gh api -X PATCH \"repos/$env:GITHUB_REPOSITORY/releases/$env:RELEASE_ID\" -F draft=false -f make_latest=false --silent";
        const string markRolling = "gh api -X PATCH \"repos/$env:GITHUB_REPOSITORY/releases/$env:ROLLING_RELEASE_ID\" -f make_latest=true --silent";
        Assert.Contains(publishDraft, publish);
        Assert.Single(Regex.Matches(publish, "make_latest=true"));
        var uploads = publish.IndexOf("gh release upload latest", StringComparison.Ordinal);
        var mark = publish.IndexOf(markRolling, StringComparison.Ordinal);
        Assert.True(uploads >= 0 && mark > uploads);
        var uploadBlock = publish[uploads..mark];
        Assert.Contains("if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }", uploadBlock);

        Assert.DoesNotContain("actions:", publish);
        Assert.Contains("permissions:\n  contents: write\n\nconcurrency:", publish);
    }
}
