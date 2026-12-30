namespace ScOWL.Databases.Network;

/// <summary>What the settings of one database product look like.</summary>
/// <param name="Product">Its name, for messages.</param>
/// <param name="Schemes">How an address of it can start, such as <c>postgresql</c>. Messages use the first.</param>
/// <param name="UsualPort">The port when none is named.</param>
/// <param name="UserIsDatabase">Whether a user without a database means the one of the same name.</param>
internal sealed record ServerKind(string Product, IReadOnlyList<string> Schemes, int UsualPort, bool UserIsDatabase);
