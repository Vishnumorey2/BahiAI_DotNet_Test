using Microsoft.AspNetCore.Mvc;
namespace BahiAI.Api.Controllers;
[ApiController][Route("api/health")]
public class HealthController:ControllerBase { [HttpGet] public IActionResult Get()=>Ok(new {status="healthy",runtime=".NET 8",timestamp=DateTime.UtcNow}); }
