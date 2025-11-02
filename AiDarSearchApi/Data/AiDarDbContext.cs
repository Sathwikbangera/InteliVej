using Microsoft.EntityFrameworkCore;
using AiDarSearchApi.Models;

namespace AiDarSearchApi.Data;

public class AiDarDbContext : DbContext
{
    public AiDarDbContext(DbContextOptions<AiDarDbContext> options) : base(options) { }

    public DbSet<SearchHistory> SearchHistories { get; set; }
}
