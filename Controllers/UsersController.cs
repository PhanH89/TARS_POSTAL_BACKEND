// Controllers/UsersController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Services;

namespace TARS_BACKEND.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Yêu cầu đăng nhập JWT
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;

        public UsersController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            var profile = await _userService.GetProfileAsync(userId.Value);
            if (profile == null) return NotFound("User không tồn tại");

            return Ok(profile);
        }

        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            var success = await _userService.UpdateProfileAsync(userId.Value, dto);
            return success ? Ok("Cập nhật thành công") : BadRequest("Cập nhật thất bại");
        }

        [HttpGet("addresses")]
        public async Task<IActionResult> GetAddresses()
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            return Ok(await _userService.GetAddressesAsync(userId.Value));
        }

        [HttpPost("addresses")]
        public async Task<IActionResult> AddAddress([FromBody] CreateAddressDto dto)
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            var result = await _userService.AddAddressAsync(userId.Value, dto);
            return Ok(result);
        }

        [HttpPut("addresses/{id}")]
        public async Task<IActionResult> UpdateAddress(long id, [FromBody] UpdateAddressDto dto)
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            var result = await _userService.UpdateAddressAsync(userId.Value, id, dto);
            return result is null ? NotFound("Không tìm thấy địa chỉ") : Ok(result);
        }

        [HttpDelete("addresses/{id}")]
        public async Task<IActionResult> DeleteAddress(long id)
        {
            long? userId = User.GetUserId();
            if (userId == null) return Unauthorized("Không thể xác thực thông tin tài khoản.");

            var success = await _userService.DeleteAddressAsync(userId.Value, id);
            return success ? Ok("Đã xóa địa chỉ") : NotFound("Không tìm thấy địa chỉ");
        }
    }
}
