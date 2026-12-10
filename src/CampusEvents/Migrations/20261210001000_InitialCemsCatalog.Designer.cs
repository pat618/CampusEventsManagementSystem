using CampusEvents.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusEvents.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261210001000_InitialCemsCatalog")]
partial class InitialCemsCatalog
{
	protected override void BuildTargetModel(ModelBuilder modelBuilder)
	{
		modelBuilder.HasAnnotation("ProductVersion", "10.0.13");

		modelBuilder.Entity("CampusEvents.Models.ApplicationUser", entity =>
		{
			entity.ToTable("AspNetUsers");
			entity.Property<string>("Id").HasMaxLength(450).ValueGeneratedNever();
			entity.Property<string>("DisplayName").IsRequired();
			entity.HasKey("Id");
		});

		modelBuilder.Entity("CampusEvents.Models.Category", entity =>
		{
			entity.ToTable("Categories");
			entity.Property<int>("Id").ValueGeneratedOnAdd();
			entity.Property<string>("Name").IsRequired();
			entity.HasKey("Id");
		});

		modelBuilder.Entity("CampusEvents.Models.Event", entity =>
		{
			entity.ToTable("Events", table =>
			{
				table.HasCheckConstraint("CK_Events_CapacityPositive", "[Capacity] > 0");
				table.HasCheckConstraint("CK_Events_StartBeforeEnd", "[StartDateTime] < [EndDateTime]");
			});
			entity.Property<int>("Id").ValueGeneratedOnAdd();
			entity.Property<string>("Title").IsRequired();
			entity.Property<string>("Description").IsRequired();
			entity.Property<string>("Location").IsRequired();
			entity.Property<DateTime>("StartDateTime");
			entity.Property<DateTime>("EndDateTime");
			entity.Property<int>("Capacity");
			entity.Property<int>("Status");
			entity.Property<DateTime>("CreatedAt");
			entity.Property<int>("CategoryId");
			entity.Property<string>("OrganizerId").IsRequired();
			entity.HasKey("Id");
		});

		modelBuilder.Entity("CampusEvents.Models.Event", entity =>
		{
			entity.HasOne("CampusEvents.Models.Category", "Category")
				.WithMany("Events")
				.HasForeignKey("CategoryId")
				.OnDelete(DeleteBehavior.Restrict)
				.IsRequired();
			entity.HasOne("CampusEvents.Models.ApplicationUser", "Organizer")
				.WithMany("OrganizedEvents")
				.HasForeignKey("OrganizerId")
				.OnDelete(DeleteBehavior.Restrict)
				.IsRequired();
			entity.Navigation("Category");
			entity.Navigation("Organizer");
		});
	}
}
