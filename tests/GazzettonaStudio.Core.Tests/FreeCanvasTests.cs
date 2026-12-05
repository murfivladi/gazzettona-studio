using System.Text.Json.Nodes;
using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class FreeCanvasTests
{
    [Fact]
    public void EnsureFrames_PlacesBlocksInsideCanvasWithoutOverlapInColumns()
    {
        var issue = IssueFactory.CreateDefault(1);
        var page = issue.Pages[0];
        FreeCanvas.EnsureFrames(page, 0);
        Assert.All(page.Blocks, b =>
        {
            Assert.NotNull(b.Frame);
            Assert.InRange(b.Frame!.X, 0, FreeCanvas.Width);
            Assert.True(b.Frame.X + b.Frame.W <= FreeCanvas.Width + 0.5);
        });
        Assert.Equal(page.Blocks.Count, page.Blocks.Select(b => b.Frame!.Z).Distinct().Count());
    }

    [Fact]
    public void Render_FreePage_UsesAbsoluteFrames()
    {
        var issue = IssueFactory.CreateDefault(1);
        var page = issue.Pages[0];
        page.Free = true;
        page.Blocks[0].Frame = new BlockFrame { X = 10, Y = 20.5, W = 140, H = 80, Rotate = -3, Z = 7 };
        var html = Renderer.Render(issue, Lang.It, new RenderOptions());
        Assert.Contains("grid free", html);
        Assert.Contains("left:10mm;top:20.5mm;width:140mm;height:80mm;z-index:7;transform:rotate(-3deg)", html);
        Assert.Contains("span-3", html);
    }

    [Fact]
    public void Clamp_KeepsFrameReachable()
    {
        var f = new BlockFrame { X = 500, Y = -900, W = 2, H = 1000, Rotate = 90 };
        FreeCanvas.Clamp(f, 1);
        Assert.Equal(FreeCanvas.MinSize, f.W);
        Assert.True(f.X <= FreeCanvas.Width);
        Assert.Equal(30, f.Rotate);
    }

    [Fact]
    public void SortByPosition_RestoresReadingOrder()
    {
        var page = new Page();
        var a = new Block { Frame = new BlockFrame { X = 100, Y = 100 } };
        var b = new Block { Frame = new BlockFrame { X = 0, Y = 0 } };
        var c = new Block { Frame = new BlockFrame { X = 120, Y = 1 } };
        page.Blocks.AddRange(new[] { a, b, c });
        FreeCanvas.SortByPosition(page);
        Assert.Equal(new[] { b, c, a }, page.Blocks);
    }

    [Fact]
    public async Task Agent_SetBlockFrame_SwitchesPageToFree()
    {
        var issue = IssueFactory.CreateDefault(1);
        var id = issue.Pages[1].Blocks[0].Id;
        var agent = new IssueAgent(new PolzaToolModelStub(), new AgentTests.FakeHost(), issue);
        var r = await agent.ExecuteAsync("set_block_frame", new JsonObject { ["block_id"] = id, ["x"] = 30, ["y"] = 40, ["w"] = 90, ["rotate"] = 5, ["layer"] = "front" });
        Assert.StartsWith("ok", r);
        Assert.True(issue.Pages[1].Free);
        var f = issue.FindBlock(id)!.Frame!;
        Assert.Equal((30d, 40d, 90d, 5d), (f.X, f.Y, f.W, f.Rotate));
        Assert.True(issue.Pages[1].Blocks.All(b => b.Id == id || b.Frame!.Z < f.Z));

        await agent.ExecuteAsync("set_page_layout", new JsonObject { ["page"] = 2, ["mode"] = "grid" });
        Assert.False(issue.Pages[1].Free);
    }

    private sealed class PolzaToolModelStub : IToolChatModel
    {
        public Task<JsonObject> StepAsync(JsonArray messages, JsonArray tools, CancellationToken ct) =>
            Task.FromResult(new JsonObject { ["role"] = "assistant", ["content"] = "ok" });
    }
}
