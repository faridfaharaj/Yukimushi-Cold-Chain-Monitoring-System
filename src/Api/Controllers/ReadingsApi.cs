using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.SqlClient;
using Readings;

namespace Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReadingsApi : ControllerBase
{
    private const int MIN_ID = 1;
    private const int NOT_A_MEMBER = 50010;
    private const int INVALID_INPUT = 50011;
    private const int DEVICE_NOT_FOUND = 50012;
    private const int DEVICE_EXISTS = 50015;
    private const int TARGET_POINTS = 2000;

    private readonly IReadingService _readingService;

    public ReadingsApi(IReadingService readingService)
    {
        _readingService = readingService;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private static int bucketFor(DateTimeOffset from, DateTimeOffset to)
    {
        return Math.Max(1, (int)Math.Ceiling((to - from).TotalSeconds / TARGET_POINTS));
    }

    private async Task<IActionResult> guard(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (SqlException ex) when (ex.Number == NOT_A_MEMBER)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (SqlException ex) when (ex.Number == INVALID_INPUT)
        {
            return BadRequest(ex.Message);
        }
        catch (SqlException ex) when (ex.Number == DEVICE_NOT_FOUND)
        {
            return NotFound();
        }
        catch (SqlException ex) when (ex.Number == DEVICE_EXISTS)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("organizations")]
    public async Task<IActionResult> Organizations(CancellationToken cancellationToken)
    {
        return Ok(await _readingService.getOrganizationsAsync(UserId, cancellationToken));
    }

    [HttpGet("organizations/{organizationId:int}/loggers")]
    public Task<IActionResult> Loggers(int organizationId, CancellationToken cancellationToken) =>
        guard(async () =>
            Ok(await _readingService.getLoggersAsync(UserId, organizationId, cancellationToken))
        );

    // groups with the ids of their devices
    [HttpGet("organizations/{organizationId:int}/group-devices")]
    public Task<IActionResult> GroupDevices(
        int organizationId,
        CancellationToken cancellationToken
    ) =>
        guard(async () =>
            Ok(
                await _readingService.getGroupsWithDevicesAsync(
                    UserId,
                    organizationId,
                    cancellationToken
                )
            )
        );

    [HttpGet("organizations/{organizationId:int}/kinds")]
    public Task<IActionResult> Kinds(int organizationId, CancellationToken cancellationToken) =>
        guard(async () =>
            Ok(await _readingService.getKindsAsync(UserId, organizationId, cancellationToken))
        );

    [HttpGet("organizations/{organizationId:int}/series")]
    public Task<IActionResult> Series(
        int organizationId,
        [FromQuery, BindRequired, StringLength(64, MinimumLength = 1)] string kind,
        [FromQuery, BindRequired] DateTimeOffset from,
        [FromQuery, BindRequired] DateTimeOffset to,
        [FromQuery] int? loggerId,
        [FromQuery] int? groupId,
        CancellationToken cancellationToken
    )
    {
        if (from > to)
        {
            return Task.FromResult<IActionResult>(
                BadRequest("from must be earlier than or equal to to.")
            );
        }

        return guard(async () =>
            Ok(
                await _readingService.getSeriesAsync(
                    UserId,
                    organizationId,
                    kind,
                    from.UtcDateTime,
                    to.UtcDateTime,
                    loggerId,
                    groupId,
                    bucketFor(from, to),
                    cancellationToken
                )
            )
        );
    }

    [HttpGet("organizations/{organizationId:int}/locations")]
    public Task<IActionResult> Locations(
        int organizationId,
        [FromQuery, BindRequired] DateTimeOffset from,
        [FromQuery, BindRequired] DateTimeOffset to,
        [FromQuery] int? loggerId,
        [FromQuery] int? groupId,
        CancellationToken cancellationToken
    )
    {
        if (from > to)
        {
            return Task.FromResult<IActionResult>(
                BadRequest("from must be earlier than or equal to to.")
            );
        }

        int bucket = bucketFor(from, to);
        return guard(async () =>
            Ok(
                await _readingService.getLocationsAsync(
                    UserId,
                    organizationId,
                    from.UtcDateTime,
                    to.UtcDateTime,
                    loggerId,
                    groupId,
                    bucket <= 1 ? 0 : bucket,
                    cancellationToken
                )
            )
        );
    }

    [HttpGet("organizations/{organizationId:int}/devices")]
    public Task<IActionResult> Devices(int organizationId, CancellationToken cancellationToken) =>
        guard(async () =>
            Ok(await _readingService.getDeviceTilesAsync(UserId, organizationId, cancellationToken))
        );

    [HttpPost("organizations/{organizationId:int}/devices")]
    public Task<IActionResult> AddDevice(
        int organizationId,
        [FromBody] AddDeviceRequest request,
        CancellationToken cancellationToken
    )
    {
        string name = (request.Name ?? "").Trim();
        string? model = string.IsNullOrWhiteSpace(request.Model) ? null : request.Model.Trim();

        if (name.Length == 0 || name.Length > 256 || (model is not null && model.Length > 256))
        {
            return Task.FromResult<IActionResult>(
                BadRequest(
                    "The name is required, and the name and model are limited to 256 characters."
                )
            );
        }

        return guard(async () =>
        {
            int id = await _readingService.addDeviceAsync(
                UserId,
                organizationId,
                name,
                model,
                cancellationToken
            );
            return Ok(new { id });
        });
    }

    [HttpGet("organizations/{organizationId:int}/devices/{loggerId:int}")]
    public Task<IActionResult> DeviceDetails(
        int organizationId,
        int loggerId,
        CancellationToken cancellationToken
    ) =>
        guard(async () =>
        {
            var details = await _readingService.getDeviceDetailsAsync(
                UserId,
                organizationId,
                loggerId,
                cancellationToken
            );
            if (details is null)
            {
                return NotFound();
            }

            return Ok(details);
        });

    [HttpPut("organizations/{organizationId:int}/devices/{loggerId:int}")]
    public Task<IActionResult> SaveDevice(
        int organizationId,
        int loggerId,
        [FromBody] DeviceSave save,
        CancellationToken cancellationToken
    ) =>
        guard(async () =>
        {
            await _readingService.saveDeviceSettingsAsync(
                UserId,
                organizationId,
                loggerId,
                save,
                cancellationToken
            );
            return NoContent();
        });
}
