namespace Identity2.Models
{
    /// <summary>
    /// Defines scopes used by Commerce
    /// </summary>
    /// <remarks>
    /// Changes to this class will with high probably have an impact on any services depending on these claims.
    /// There are tests in the corresponding test project validating that these constants are unchanged.
    /// Please update the tests when adding new constants here.
    /// </remarks>
    public static class CommerceScopes
    {
        public static readonly string Commerce = "commerce";

        public static readonly string CommerceId = "commerce-id";

        public static readonly string ChoiceECommerce = "choiceecommerce";

        public static readonly string Orders = "ordermanagement";

        public static readonly string Content = "content";

        public static readonly string Trip = "trip";

        public static readonly string AiService = "aiservice";
    }
}
