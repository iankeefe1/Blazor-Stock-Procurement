namespace StockApp.Shared.Dtos
{
    /// <summary>The menus a role can access (ids of Menus with IsMenu = true).</summary>
    public class RoleMenuDto
    {
        public int RoleId { get; set; }

        /// <summary>Output only.</summary>
        public string RoleName { get; set; } = "";

        /// <summary>Output only. Administrator can access everything and cannot be restricted.</summary>
        public bool IsAdministrator { get; set; }

        public List<int> MenuIds { get; set; } = [];
    }
}