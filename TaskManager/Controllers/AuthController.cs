
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using TaskManager;
using TaskManager.Entities;
using TaskManager.Repository;

namespace TaskManager.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly JwtCreator _jwtCreator;
        private readonly IUserRepository _userRepository;

        public AuthController(JwtCreator jwtCreator, IUserRepository userRepository)
        {
            _jwtCreator = jwtCreator;
            _userRepository = userRepository;
        }

        public record LoginRequest(string Login, string Password);

        public record RegisterRequest(string Login, string Password);

        public record TokenPair(string AccessToken, string RefreshToken, string Role);

        [HttpPost("login")]
        public ActionResult<TokenPair> Login([FromBody] LoginRequest loginRequest)
        {
            if (string.IsNullOrWhiteSpace(loginRequest.Login) || string.IsNullOrEmpty(loginRequest.Password))
                return BadRequest("Login and password are required");

            var user = _userRepository.GetByLogin(loginRequest.Login);

            if (user == null)
                return Unauthorized("Username is incorrect");

            // В БД лежит BCrypt-хеш — проверяем через Verify, а не сравнением строк.
            if (!BCrypt.Net.BCrypt.Verify(loginRequest.Password, user.Password))
                return Unauthorized("Password is incorrect");

            string refreshToken = Guid.NewGuid().ToString();

            _userRepository.SetRefreshToken(refreshToken, user.Id);

            string authToken = _jwtCreator.Create(user.Role, user.Id);

            return new TokenPair(authToken, refreshToken, user.Role);
        }

        [Authorize]
        [HttpGet("check")]
        public ActionResult<string> CheckLogin()
        {
            string userName = HttpContext.User.Identity!.Name!;
            return Ok(userName);

        }

        [HttpPost("register")]
        public ActionResult<TokenPair> Register([FromBody] RegisterRequest registerRequest)
        {
            if (string.IsNullOrWhiteSpace(registerRequest.Login) || registerRequest.Login.Trim().Length < 3)
                return BadRequest("Login must be at least 3 characters");
            if (string.IsNullOrEmpty(registerRequest.Password) || registerRequest.Password.Length < 6)
                return BadRequest("Password must be at least 6 characters");

            string login = registerRequest.Login.Trim();

            var createdUser = _userRepository.GetByLogin(login);
            if (createdUser is not null)
            {
                return BadRequest("user already exist");
            }
            User newUser = new()
            {
                Login = login,
                // Храним только хеш: открытый пароль в БД не попадает
                Password = BCrypt.Net.BCrypt.HashPassword(registerRequest.Password),
                Role = UserRole.User
            };

            int? newUserData = _userRepository.CreateUser(newUser);

            if (newUserData == null)
                return BadRequest("User cannot be created");

            newUser.Id = newUserData.Value;

            string refreshToken = Guid.NewGuid().ToString();

            _userRepository.SetRefreshToken(refreshToken, newUser.Id);

            string authToken = _jwtCreator.Create(newUser.Role, newUser.Id);

            return new TokenPair(authToken, refreshToken, newUser.Role);
        }

        [HttpGet("refresh/{refreshToken}")]
        public ActionResult<TokenPair> Refresh([FromRoute] string refreshToken)
        {
            var users = _userRepository.GetAll();

            var user = users.FirstOrDefault(u => u.RefreshToken == refreshToken);

            if (user == null)
                return Unauthorized("Refresh token is incorrect");

            string newRefreshToken = Guid.NewGuid().ToString();

            _userRepository.SetRefreshToken(newRefreshToken, user.Id);

            string authToken = _jwtCreator.Create(user.Role, user.Id);

            return new TokenPair(authToken, newRefreshToken, user.Role);
        }

        [Authorize]
        [HttpGet]
        public ActionResult<List<User>> GetAllUsers()
        {
            return _userRepository.GetAll().ToList();
        }

        [Authorize(Roles = UserRole.Admin)]
        [HttpDelete("{userId:int}")]
        public ActionResult DeleteUser([FromRoute] int userId)
        {
            if (_userRepository.Delete(userId))
            {
                return NoContent();
            }
            else
            {
                return BadRequest();
            }
        }
    }
}