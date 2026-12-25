using ImobiManager.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    // Trigger-only migration: no model change, so the target model is inherited from the previous migration.
    [DbContext(typeof(AppDbContext))]
    [Migration("20261225170000_VistoriaFotosTrigger")]
    partial class VistoriaFotosTrigger
    {
    }
}
