using System.Collections.Generic;

namespace AtelierPC.ViewModels;

public sealed record CheckGroup(string Title, IReadOnlyList<CheckRow> Items);
