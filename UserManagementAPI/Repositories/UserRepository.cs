using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using UserManagementAPI.Data;
using UserManagementAPI.Dtos;
using UserManagementAPI.Models;

namespace UserManagementAPI.Repositories;

public interface IUserRepository
{
    Task<UserResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default);
}

public class UserRepository(AppDbContext db) : IUserRepository
{
    // Projection ngay trong SQL: chỉ SELECT các cột cần, không track entity
    private static readonly Expression<Func<User, UserResponseDto>> ToDto =
        u => new UserResponseDto(u.Id, u.Name, u.Email);

    public Task<UserResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default)
        => db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);
}
