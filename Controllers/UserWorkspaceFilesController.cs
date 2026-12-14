using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CollabSpace.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/user-workspace")]
    public class UserWorkspaceFilesController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;

        public UserWorkspaceFilesController(IWebHostEnvironment env)
        {
            _env = env;
        }

        [HttpPost("upload-folder")]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> UploadFolder(
            [FromForm] string? subPath,
            [FromForm] List<IFormFile> files,
            [FromForm] List<string> relativePaths)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            if (files == null || files.Count == 0)
                return BadRequest("No files received.");

            var userRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "user-workspaces", userId));
            var targetBase = string.IsNullOrWhiteSpace(subPath)
                ? userRoot
                : Path.GetFullPath(Path.Combine(new[] { userRoot }
                    .Concat(subPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                    .ToArray()));

            if (!targetBase.StartsWith(userRoot, StringComparison.OrdinalIgnoreCase))
                return BadRequest("Invalid target path.");

            Directory.CreateDirectory(targetBase);

            int savedCount = 0;
            for (int i = 0; i < files.Count; i++)
            {
                var file = files[i];
                var relPath = (i < relativePaths.Count && !string.IsNullOrWhiteSpace(relativePaths[i]))
                    ? relativePaths[i]
                    : file.FileName;

                var parts = relPath.Replace('\\', '/')
                    .Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p != "." && p != "..")
                    .ToArray();

                if (parts.Length == 0) continue;

                var fullDest = Path.GetFullPath(Path.Combine(new[] { targetBase }.Concat(parts).ToArray()));
                if (!fullDest.StartsWith(targetBase, StringComparison.OrdinalIgnoreCase))
                    continue;

                var dir = Path.GetDirectoryName(fullDest);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                await using var stream = new FileStream(fullDest, FileMode.Create);
                await file.CopyToAsync(stream);
                savedCount++;
            }

            return Ok(new { savedCount });
        }
    }
}