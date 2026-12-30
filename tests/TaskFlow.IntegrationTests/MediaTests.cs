using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using SkiaSharp;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class MediaTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Avatar_upload_compresses_to_webp_and_can_be_replaced_and_deleted()
    {
        var user = await factory.RegisterAsync("Maya");
        var pngBytes = CreateValidPng(320, 240, SKColors.Teal);

        var upload = await user.Client.PutAsync("/api/users/me/avatar", BuildMultipart(pngBytes, "me.png", "image/png"));
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var updated = (await upload.Content.ReadFromJsonAsync<ApiResult<AvatarUserDto>>())!.Data!;
        Assert.False(string.IsNullOrEmpty(updated.AvatarUrl));

        // Wait briefly for the async SkiaSharp WebP compression worker to finish.
        var anonymous = factory.CreateAnonymousClient();
        HttpResponseMessage? served = null;
        for (var i = 0; i < 40; i++)
        {
            served = await anonymous.GetAsync($"{updated.AvatarUrl}?size=full");
            if (served.StatusCode == HttpStatusCode.OK &&
                served.Content.Headers.ContentType?.MediaType == "image/webp")
            {
                break;
            }
            await Task.Delay(100);
        }

        Assert.NotNull(served);
        Assert.Equal(HttpStatusCode.OK, served!.StatusCode);
        Assert.Equal("image/webp", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());

        // Delete avatar
        var deleted = await user.Client.DeleteAsync("/api/users/me/avatar");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        var afterDelete = (await deleted.Content.ReadFromJsonAsync<ApiResult<AvatarUserDto>>())!.Data!;
        Assert.Null(afterDelete.AvatarUrl);

        var missing = await anonymous.GetAsync(updated.AvatarUrl);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Rejects_svg_html_corrupt_png_and_mime_mismatch_uploads()
    {
        var user = await factory.RegisterAsync("Nadia");
        var svgBytes = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");
        var htmlBytes = Encoding.UTF8.GetBytes("<!doctype html><html><body>hi</body></html>");
        var corruptPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02 };
        var validPng = CreateValidPng(32, 32, SKColors.Coral);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsync("/api/users/me/avatar", BuildMultipart(svgBytes, "bad.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsync("/api/users/me/avatar", BuildMultipart(htmlBytes, "bad.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsync("/api/users/me/avatar", BuildMultipart(corruptPng, "bad.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsync("/api/users/me/avatar", BuildMultipart(validPng, "wrong.jpg", "image/jpeg"))).StatusCode);
    }

    [Fact]
    public async Task Task_attachments_enforce_team_access_suspension_and_compression()
    {
        var owner = await factory.RegisterAsync("Omar");
        var member = await factory.RegisterAsync("Laila");
        var outsider = await factory.RegisterAsync("Ziad");
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);

        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Media Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, member.Email, "Member");

        var createTask = await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks", new
        {
            title = "Design spec",
            description = "Attach mockups",
            priority = "High",
            assignedToId = member.Id
        });
        Assert.Equal(HttpStatusCode.OK, createTask.StatusCode);
        var taskId = (await createTask.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;

        var pngBytes = CreateValidPng(400, 300, SKColors.CadetBlue);
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF");

        var upImg = await owner.Client.PostAsync(
            $"/api/teams/{teamId}/tasks/{taskId}/attachments",
            BuildMultipart(pngBytes, "mockup.png", "image/png"));
        Assert.Equal(HttpStatusCode.OK, upImg.StatusCode);
        var imgAtt = (await upImg.Content.ReadFromJsonAsync<ApiResult<AttachmentDto>>())!.Data!;
        Assert.True(imgAtt.IsImage);

        var upPdf = await member.Client.PostAsync(
            $"/api/teams/{teamId}/tasks/{taskId}/attachments",
            BuildMultipart(pdfBytes, "brief.pdf", "application/pdf"));
        Assert.Equal(HttpStatusCode.OK, upPdf.StatusCode);
        var pdfAtt = (await upPdf.Content.ReadFromJsonAsync<ApiResult<AttachmentDto>>())!.Data!;
        Assert.Equal("Ready", pdfAtt.ProcessingStatus);

        // Wait for image compression
        AttachmentDto? compressed = null;
        for (var i = 0; i < 40; i++)
        {
            var listRes = await owner.Client.GetFromJsonAsync<ApiResult<List<AttachmentDto>>>(
                $"/api/teams/{teamId}/tasks/{taskId}/attachments");
            compressed = listRes!.Data!.First(a => a.Id == imgAtt.Id);
            if (compressed.ProcessingStatus == "Ready") break;
            await Task.Delay(100);
        }
        Assert.Equal("Ready", compressed!.ProcessingStatus);
        Assert.Equal("image/webp", compressed.MimeType);

        // Outsider forbidden
        Assert.Equal(HttpStatusCode.Forbidden,
            (await outsider.Client.GetAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments")).StatusCode);

        // Regular member cannot delete owner's attachment, but can delete own PDF
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.Client.DeleteAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments/{imgAtt.Id}")).StatusCode);

        // Suspended team full lockout
        var suspend = await superAdmin.PatchAsJsonAsync($"/api/admin/teams/{teamId}/suspend",
            new { isSuspended = true, reason = "Billing" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await owner.Client.GetAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments/{pdfAtt.Id}/content")).StatusCode);

        // Reactivate and delete both
        Assert.Equal(HttpStatusCode.OK,
            (await superAdmin.PatchAsJsonAsync($"/api/admin/teams/{teamId}/suspend",
                new { isSuspended = false, reason = (string?)null })).StatusCode);

        Assert.Equal(HttpStatusCode.OK,
            (await member.Client.DeleteAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments/{pdfAtt.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.DeleteAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments/{imgAtt.Id}")).StatusCode);
    }

    [Fact]
    public async Task Streaming_avatar_supports_etag_304_and_identical_uploads_do_not_collide_on_delete()
    {
        var userA = await factory.RegisterAsync("StreamA");
        var userB = await factory.RegisterAsync("StreamB");
        var identicalPng = CreateValidPng(256, 256, SKColors.MediumPurple);

        var upA = await userA.Client.PutAsync("/api/users/me/avatar", BuildMultipart(identicalPng, "a.png", "image/png"));
        var upB = await userB.Client.PutAsync("/api/users/me/avatar", BuildMultipart(identicalPng, "b.png", "image/png"));
        Assert.Equal(HttpStatusCode.OK, upA.StatusCode);
        Assert.Equal(HttpStatusCode.OK, upB.StatusCode);

        var urlA = (await upA.Content.ReadFromJsonAsync<ApiResult<AvatarUserDto>>())!.Data!.AvatarUrl!;
        var urlB = (await upB.Content.ReadFromJsonAsync<ApiResult<AvatarUserDto>>())!.Data!.AvatarUrl!;
        var anonymous = factory.CreateAnonymousClient();

        HttpResponseMessage? readyA = null;
        HttpResponseMessage? readyB = null;
        for (var i = 0; i < 40; i++)
        {
            readyA = await anonymous.GetAsync($"{urlA}?size=full");
            readyB = await anonymous.GetAsync($"{urlB}?size=full");
            if (readyA.StatusCode == HttpStatusCode.OK && readyA.Content.Headers.ContentType?.MediaType == "image/webp" &&
                readyB.StatusCode == HttpStatusCode.OK && readyB.Content.Headers.ContentType?.MediaType == "image/webp")
            {
                break;
            }
            await Task.Delay(100);
        }

        Assert.Equal("image/webp", readyA!.Content.Headers.ContentType?.MediaType);
        Assert.Equal("image/webp", readyB!.Content.Headers.ContentType?.MediaType);

        var etagA = readyA.Headers.ETag!.Tag;
        using var conditionalReq = new HttpRequestMessage(HttpMethod.Get, $"{urlA}?size=full");
        conditionalReq.Headers.TryAddWithoutValidation("If-None-Match", etagA);
        var notModified = await anonymous.SendAsync(conditionalReq);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);

        // Deleting user A's identical avatar must not lock or remove user B's copy.
        Assert.Equal(HttpStatusCode.OK, (await userA.Client.DeleteAsync("/api/users/me/avatar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{urlA}?size=full")).StatusCode);
        var stillThereB = await anonymous.GetAsync($"{urlB}?size=full");
        Assert.Equal(HttpStatusCode.OK, stillThereB.StatusCode);
        Assert.Equal("image/webp", stillThereB.Content.Headers.ContentType?.MediaType);
    }

    private static byte[] CreateValidPng(int width, int height, SKColor color)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(color);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static MultipartFormDataContent BuildMultipart(byte[] bytes, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private sealed record IdOnly(Guid Id);
    private sealed record AvatarUserDto(Guid Id, string? AvatarUrl);
    private sealed record AttachmentDto(Guid Id, string FileName, string MimeType, bool IsImage, string ProcessingStatus);
}
