using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RingFeed.API.Data.Repositories;
using RingFeed.API.Models.DTOs;
using RingFeed.API.Security;

namespace RingFeed.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IRingFeedRepository _repo;
        public AuthController(IRingFeedRepository repo) => _repo = repo;

        // POST /api/auth/login  { "username": "...", "password": "..." }
        // Başarılıysa { tokenType, accessToken, expiresIn, refreshToken } döner.
        // Sonraki isteklerde "Authorization: Bearer <accessToken>" başlığı gönderilir.
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            var user = await _repo.GetActiveUserWithRolesAsync(dto.Username.Trim());

            if (user == null)
            {
                PasswordHasher.SimulateVerify(dto.Password);
                return Unauthorized(new { message = "Kullanıcı adı veya şifre hatalı." });
            }

            if (!PasswordHasher.Verify(dto.Password, user.PasswordHash))
                return Unauthorized(new { message = "Kullanıcı adı veya şifre hatalı." });

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.Username)
            };
            claims.AddRange(user.UserRoles.Select(ur => new Claim(ClaimTypes.Role, ur.Role.Name)));

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, BearerTokenDefaults.AuthenticationScheme));
            return SignIn(principal, BearerTokenDefaults.AuthenticationScheme);
        }

        // GET /api/auth/me  -> token geçerli mi, kim giriş yapmış?
        [HttpGet("me")]
        [Authorize]
        public IActionResult Me() => Ok(new
        {
            id = User.FindFirstValue(ClaimTypes.NameIdentifier),
            username = User.Identity?.Name,
            roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value)
        });
    }
}
