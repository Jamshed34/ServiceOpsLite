using Microsoft.AspNetCore.Mvc;
using ServiceOpsLite.Application.System;

namespace ServiceOpsLite.Api.Controllers.v1;

[ApiController]
[Route("api/v1/system")]
public sealed class SystemController(ISystemInfoService systemInfoService) : ControllerBase
{
    /// <summary>
    /// Returns basic non-sensitive application metadata.
    /// </summary>
    [HttpGet("info")]
    [ProducesResponseType(typeof(SystemInfoDto), StatusCodes.Status200OK)]
    public ActionResult<SystemInfoDto> GetInfo()
    {
        return Ok(systemInfoService.GetSystemInfo());
    }
}
