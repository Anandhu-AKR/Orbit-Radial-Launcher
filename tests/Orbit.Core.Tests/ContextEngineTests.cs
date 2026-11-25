using System;
using System.Collections.Generic;
using Orbit.Actions.Context;
using Orbit.Core.Models;
using Xunit;

namespace Orbit.Core.Tests;

public class ContextEngineTests
{
    private readonly ContextClassifier _classifier = new();

    [Theory]
    [InlineData("https://github.com/dotnet/csharplang")]
    [InlineData("http://example.org/test?query=123")]
    [InlineData("https://learn.microsoft.com/en-us/dotnet/csharp/")]
    public void ContextClassifier_Recognizes_Valid_Urls(string url)
    {
        var context = _classifier.Classify(url, null, null);
        Assert.Equal(ContextType.Url, context);
    }

    [Fact]
    public void ContextClassifier_Recognizes_Www_Urls()
    {
        var context = _classifier.Classify("www.wikipedia.org", null, null);
        Assert.Equal(ContextType.Url, context);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file://c:/autoexec.bat")]
    [InlineData("data:text/html,test")]
    public void ContextClassifier_Rejects_Invalid_Or_Disallowed_Url_Schemes(string candidate)
    {
        var context = _classifier.Classify(candidate, null, null);
        Assert.Equal(ContextType.TextSelection, context);
    }

    [Fact]
    public void ContextClassifier_Sanitizes_Tracking_Parameters()
    {
        string dirtyUrl = "https://example.com/item?utm_source=twitter&utm_medium=social&utm_campaign=launch&ref=track&id=42";
        string cleanUrl = _classifier.SanitizeUrl(dirtyUrl);

        Assert.Contains("id=42", cleanUrl);
        Assert.DoesNotContain("utm_source", cleanUrl);
        Assert.DoesNotContain("utm_medium", cleanUrl);
        Assert.DoesNotContain("utm_campaign", cleanUrl);
        Assert.DoesNotContain("ref=track", cleanUrl);
    }

    [Fact]
    public void ContextClassifier_Recognizes_FileSelection_Over_Text()
    {
        var files = new List<string> { @"C:\data\file1.txt", @"C:\data\file2.png" };
        var context = _classifier.Classify("Some text", files, null);
        Assert.Equal(ContextType.FileSelection, context);
    }

    [Fact]
    public void ContextClassifier_Recognizes_Folder_When_Provided_And_No_Files()
    {
        var context = _classifier.Classify(null, null, @"C:\Users\Documents");
        Assert.Equal(ContextType.Folder, context);
    }

    [Fact]
    public void ContextClassifier_Falls_Back_To_TextSelection_When_Plain_Text()
    {
        var context = _classifier.Classify("Hello world, this is a plain text sentence.", null, null);
        Assert.Equal(ContextType.TextSelection, context);
    }

    [Fact]
    public void ContextClassifier_Returns_None_When_Null_Or_Whitespace()
    {
        var context1 = _classifier.Classify(null, null, null);
        Assert.Equal(ContextType.None, context1);

        var context2 = _classifier.Classify("   \r\n\t  ", null, null);
        Assert.Equal(ContextType.None, context2);
    }

    [Fact]
    public void ContextSnapshot_IsExpired_Calculates_Ttl_Correctly()
    {
        var fresh = new ContextSnapshot
        {
            ExpiresAt = DateTime.UtcNow.AddSeconds(10)
        };
        Assert.False(fresh.IsExpired);

        var expired = new ContextSnapshot
        {
            ExpiresAt = DateTime.UtcNow.AddSeconds(-10)
        };
        Assert.True(expired.IsExpired);
    }

    [Fact]
    public void ContextCaptureResult_Factory_Methods_Set_Proper_Status()
    {
        var snapshot = new ContextSnapshot
        {
            PrimaryContextType = ContextType.TextSelection,
            SelectedText = "sample text",
            SelectedFilePaths = new List<string> { @"C:\test.txt" },
            OriginalProcessName = "TestApp"
        };

        var successResult = ContextCaptureResult.Success(snapshot, 25);

        Assert.Equal(ContextCaptureStatus.Success, successResult.Status);
        Assert.NotNull(successResult.Snapshot);
        Assert.Equal(ContextType.TextSelection, successResult.Snapshot.PrimaryContextType);
        Assert.Equal("sample text", successResult.Snapshot.SelectedText);
        Assert.Single(successResult.Snapshot.SelectedFilePaths);
        Assert.Equal("TestApp", successResult.Snapshot.OriginalProcessName);

        var emptyResult = ContextCaptureResult.NoSelection("TestProvider", 15);
        Assert.Equal(ContextCaptureStatus.NoSelection, emptyResult.Status);
        Assert.Null(emptyResult.Snapshot);

        var timeoutResult = ContextCaptureResult.Timeout(350);
        Assert.Equal(ContextCaptureStatus.Timeout, timeoutResult.Status);
        Assert.Equal("Context capture timed out", timeoutResult.ErrorMessage);
    }
}
