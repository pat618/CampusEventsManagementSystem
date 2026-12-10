namespace CampusEvents.Models;

using Microsoft.AspNetCore.Identity;

public class ApplicationUser : IdentityUser
{
	public string DisplayName { get; set; } = string.Empty;

	public ICollection<Event> OrganizedEvents { get; set; } = new List<Event>();
}
