using Hotel.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Admin.Services;

public static class Db
{
    public const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=HotelReservationDB;Trusted_Connection=True;TrustServerCertificate=True;";

    public static HotelDbContext Create()
    {
        var options = new DbContextOptionsBuilder<HotelDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new HotelDbContext(options);
    }
}
