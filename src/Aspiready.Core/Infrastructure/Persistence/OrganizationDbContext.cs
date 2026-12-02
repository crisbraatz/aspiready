using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class OrganizationDbContext(DbContextOptions<OrganizationDbContext> options) : DbContext(options);