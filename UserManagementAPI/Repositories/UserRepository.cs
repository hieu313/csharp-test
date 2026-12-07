using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using UserManagementAPI.Data;
using UserManagementAPI.Dtos;
using UserManagementAPI.Models;

namespace UserManagementAPI.Repositories;

public interface IUserRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
    Task<UserResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default);
    Task IncreaseOrderCountAsync(Guid userId, CancellationToken ct = default);
}

public class UserRepository(AppDbContext db) : IUserRepository
{
    // Projection ngay trong SQL: chỉ SELECT các cột cần, không track entity
    private static readonly Expression<Func<User, UserResponseDto>> ToDto =
        u => new UserResponseDto(u.Id, u.Name, u.Email, u.OrderCount);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default)
        => db.Users.AnyAsync(u => u.Id == id, ct);

    public Task<UserResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default)
        => db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);

    public Task IncreaseOrderCountAsync(Guid userId, CancellationToken ct = default)
        => db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.OrderCount, u => u.OrderCount + 1), ct);
}
