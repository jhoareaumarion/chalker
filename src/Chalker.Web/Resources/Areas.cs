namespace Chalker.Web.Resources;

// One marker type per resource file (ADR 0009): IStringLocalizer<Common> reads Resources/Common.fr.resx.

/// <summary>Navigation, buttons, dates, the home page.</summary>
public sealed class Common;

/// <summary>Sign-in and the error pages.</summary>
public sealed class Errors;

/// <summary>The profile page.</summary>
public sealed class Profile;

/// <summary>The bug report page.</summary>
public sealed class Feedback;

/// <summary>The lift catalogue.</summary>
public sealed class Lifts;

/// <summary>Rep-max records and PRs.</summary>
public sealed class Prs;

/// <summary>Training sessions and their parts.</summary>
public sealed class Sessions;

/// <summary>The skill tree and achievements.</summary>
public sealed class Skills;

/// <summary>The apps catalogue (#855).</summary>
public sealed class Apps;

/// <summary>The public privacy page (#944) and the links to it.</summary>
public sealed class Privacy;

/// <summary>What the site says of the app that replaces it, and of being read only (#1139).</summary>
public sealed class Switch;
