namespace StockApp.Shared.Dtos
{
    /// <summary>One employee with a role (list of a role) or an employee that can be assigned (assign dialog).</summary>
    public class RoleUserDto
    {
        /// <summary>RoleUsers.Id. 0 for employees that are not assigned yet.</summary>
        public int Id { get; set; }

        public int RoleId { get; set; }
        public string? RoleName { get; set; }

        public int EmployeeId { get; set; }
        public string Nik { get; set; } = "";
        public string Name { get; set; } = "";
        public string Position { get; set; } = "";
    }

    /// <summary>Assign employees to a role. An employee that has another role is moved to this one.</summary>
    public class RoleUserCreateDto
    {
        public int RoleId { get; set; }
        public List<int> EmployeeIds { get; set; } = [];
    }
}