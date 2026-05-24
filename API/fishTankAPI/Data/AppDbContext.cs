using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.models;

namespace FISHTANKAPI.Data
{
    
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<PH> pHs { get; set; }
        public DbSet<Temperature> temperatures { get; set; }
        public DbSet<Turb> turbs { get; set; }
        public DbSet<Oxygen> oxygens { get; set; }
        public DbSet<Image> images { get; set; }
        public DbSet<Feed> feeds { get; set; }
        public DbSet<Login> logins { get; set; }
        public DbSet<Device> devices { get; set; }
        public DbSet<PlainImage> plainImages { get; set; } 
        public DbSet<DeviceUser> deviceUsers { get; set; }
        //Parameterless constructor
        public AppDbContext() : base(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=app.db").Options){}
    }
}
