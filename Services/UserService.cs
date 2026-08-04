using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services
{
    // 1. Khai báo Interface ngay trong file này
    public interface IUserService
    {
        Task<UserProfileDto?> GetProfileAsync(long userId);
        Task<bool> UpdateProfileAsync(long userId, UpdateProfileDto dto);
        Task<List<AddressDto>> GetAddressesAsync(long userId);
        Task<AddressDto> AddAddressAsync(long userId, CreateAddressDto dto);
        Task<AddressDto?> UpdateAddressAsync(long userId, long addressId, UpdateAddressDto dto);
        Task<bool> DeleteAddressAsync(long userId, long addressId);
    }

    // 2. Class triển khai Interface bên dưới
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext _db;

        public UserService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<UserProfileDto?> GetProfileAsync(long userId)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null) return null;

            return new UserProfileDto
            {
                Id = user.Id,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                Email = user.Email
            };
        }

        public async Task<bool> UpdateProfileAsync(long userId, UpdateProfileDto dto)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null) return false;

            user.FullName = dto.FullName;
            user.Email = dto.Email;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<List<AddressDto>> GetAddressesAsync(long userId)
        {
            return await _db.UserAddresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .Select(a => new AddressDto
                {
                    Id = a.Id,
                    ContactName = a.ContactName,
                    ContactPhone = a.ContactPhone,
                    Address = a.Address,
                    Province = a.Province,
                    Pincode = a.Pincode,
                    IsDefault = a.IsDefault
                }).ToListAsync();
        }

        public async Task<AddressDto> AddAddressAsync(long userId, CreateAddressDto dto)
        {
            if (dto.IsDefault)
            {
                var existingDefaults = await _db.UserAddresses
                    .Where(a => a.UserId == userId && a.IsDefault)
                    .ToListAsync();
                foreach (var item in existingDefaults) item.IsDefault = false;
            }

            var entity = new UserAddress
            {
                UserId = userId,
                ContactName = dto.ContactName,
                ContactPhone = dto.ContactPhone,
                Address = dto.Address,
                Province = dto.Province,
                Pincode = dto.Pincode,
                IsDefault = dto.IsDefault
            };

            _db.UserAddresses.Add(entity);
            await _db.SaveChangesAsync();

            return new AddressDto
            {
                Id = entity.Id,
                ContactName = entity.ContactName,
                ContactPhone = entity.ContactPhone,
                Address = entity.Address,
                Province = entity.Province,
                Pincode = entity.Pincode,
                IsDefault = entity.IsDefault
            };
        }

        public async Task<AddressDto?> UpdateAddressAsync(long userId, long addressId, UpdateAddressDto dto)
        {
            var entity = await _db.UserAddresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
            if (entity == null) return null;

            if (dto.IsDefault)
            {
                var existingDefaults = await _db.UserAddresses
                    .Where(a => a.UserId == userId && a.Id != addressId && a.IsDefault)
                    .ToListAsync();
                foreach (var item in existingDefaults) item.IsDefault = false;
            }

            entity.ContactName = dto.ContactName;
            entity.ContactPhone = dto.ContactPhone;
            entity.Address = dto.Address;
            entity.Province = dto.Province;
            entity.Pincode = dto.Pincode;
            entity.IsDefault = dto.IsDefault;
            await _db.SaveChangesAsync();

            return new AddressDto
            {
                Id = entity.Id,
                ContactName = entity.ContactName,
                ContactPhone = entity.ContactPhone,
                Address = entity.Address,
                Province = entity.Province,
                Pincode = entity.Pincode,
                IsDefault = entity.IsDefault
            };
        }

        public async Task<bool> DeleteAddressAsync(long userId, long addressId)
        {
            var item = await _db.UserAddresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
            if (item == null) return false;

            _db.UserAddresses.Remove(item);
            await _db.SaveChangesAsync();
            return true;
        }
    }
}
