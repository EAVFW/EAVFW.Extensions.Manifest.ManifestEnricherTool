using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

[Flags]
public enum KeyValue
{
    Text = 1,
    Number = 2,
    Flag = 4,
    /// <summary>A list of texts.</summary>
    Texts = 8,
    /// <summary>Anything the framework hands on without looking.</summary>
    Any = 16,
    /// <summary>Yes, no, or an expression that gives one of them.</summary>
    Rule = Text | Flag,
}

/// <summary>What a key means and what may stand there.</summary>
/// <param name="Shape">What an object there looks like.</param>
/// <param name="Words">What a text is chosen from. An editor offers them.</param>
public sealed record ManifestKey(string Description, KeyValue Values, ManifestShape Shape, string[] Words);

/// <summary>A kind of object in the manifest.</summary>
public sealed class ManifestShape(string name, string description)
{
    public string Name { get; } = name;

    public string Description { get; } = description;

    public Dictionary<string, ManifestKey> Keys { get; } = [];

    /// <summary>What stands under names one chooses, as under <c>entities</c>. Null when the names are given.</summary>
    public ManifestKey Each { get; private set; }

    /// <summary>One of the entries of a map may also be written directly, as in <c>sitemap</c>.</summary>
    public ManifestShape Single { get; private set; }

    public ManifestShape Key(string name, string description, KeyValue values = KeyValue.Text, params string[] words)
    {
        Keys.Add(name, new ManifestKey(description, values, null, words));
        return this;
    }

    public ManifestShape Key(string name, string description, ManifestShape shape, KeyValue values = 0, params string[] words)
    {
        Keys.Add(name, new ManifestKey(description, values, shape, words));
        return this;
    }

    public static ManifestShape MapOf(string name, string description, ManifestShape shape, KeyValue values = 0) =>
        new(name, description) { Each = new ManifestKey(shape?.Description ?? description, values, shape, []) };

    public ManifestShape OrSingle(ManifestShape shape)
    {
        Single = shape;
        return this;
    }

    /// <summary>What this object looks like.</summary>
    public ManifestShape For(ManifestNode node) =>
        Single != null && (node.Members.All(member => !member.Value.IsObject) ||
            node.Members.Any(member => !member.Value.IsObject && Single.Keys.ContainsKey(member.Name))) ? Single : this;
}

/// <summary>
/// All the keys of a manifest that somebody reads: the generation, the framework or the user interface.
/// This is the only list of them. The rule <c>unknown-key</c> and the JSON schema for editors are both made from it.
/// </summary>
public static class ManifestKeys
{
    /// <summary>The types a column can have. The names count in capital and small letters alike.</summary>
    public static readonly string[] AttributeTypes =
    [
        "string", "text", "multilinetext", "integer", "decimal", "boolean", "date", "datetime", "time", "choice", "choices",
        "lookup", "polylookup", "binary", "guid", "int", "number", "point", "customer",
    ];

    /// <summary>Those the user interface has no field for.</summary>
    public static readonly string[] TypesWithoutField = ["int", "number", "point", "customer"];

    /// <summary>What an editor offers.</summary>
    private static readonly string[] OfferedTypes = [.. AttributeTypes.Except(TypesWithoutField)];

    public static readonly string[] CascadeWords = ["noaction", "restrict", "cascade", "setnull", "setdefault"];

    public static readonly string[] FormTypes = ["Main", "Modal", "QuickCreate"];

    public static readonly string[] SortWords = ["ascending", "descending"];

    public static readonly string[] StandardCommands = ["new", "save", "delete"];

    private const string RuleOrFlag = "true, false or an expression.";

    public static readonly ManifestShape Roles = new ManifestShape("roles", "Which roles the user interface shows this part to.")
        .Key("allowed", "The names of the Security Roles, exactly as they are in the app.", KeyValue.Texts);

    private static readonly ManifestShape Icon = new ManifestShape("iconProps", "An icon.")
        .Key("iconName", "The name of the icon.")
        .Key("styles", "Settings for the icon.", KeyValue.Any);

    public static readonly ManifestShape SitemapPlace = new ManifestShape("sitemapPlace", "One place in the navigation.")
        .Key("app", "The key of the app under apps. Always write it.")
        .Key("area", "The part of the app. It is shown as it is written.")
        .Key("group", "A heading within the area.")
        .Key("order", "The place within the group, lowest first.", KeyValue.Number)
        .Key("title", "Another name than the plural name of the entity. It is the same in every language.")
        .Key("viewName", "The key of the view it opens.")
        .Key("dashboards", "The dashboards of the group.", KeyValue.Any)
        .Key("roles", "Which roles see the entry.", Roles)
        .Key("locale", "The name in other languages.", KeyValue.Any);

    private static readonly ManifestShape Sitemap = ManifestShape
        .MapOf("sitemap", "Where it stands in the navigation: one place, or several with a key each.", SitemapPlace)
        .OrSingle(SitemapPlace);

    public static readonly ManifestShape Action = new ManifestShape("commandAction", "One step of a command.")
        .Key("type", "What the step does.", KeyValue.Text, "UpdateRecord", "SaveForm")
        .Key("inputs", "What the step needs.", new ManifestShape("actionInputs", "What the step needs.")
            .Key("data", "The values to fill in, by logical name.", KeyValue.Any))
        .Key("runAfter", "The steps this one waits for, each with a list of Succeeded and Failed.", KeyValue.Any);

    private static readonly ManifestShape Actions = ManifestShape.MapOf("commandActions", "The steps of the command, by name.", Action);

    public static readonly ManifestShape Command = new ManifestShape("command", "A command above a list or a form.")
        .Key("visible", RuleOrFlag, KeyValue.Rule)
        .Key("disabled", RuleOrFlag, KeyValue.Rule)
        .Key("supportQuickCreate", "true opens a small form beside the page. It needs a form of the type QuickCreate.", KeyValue.Flag)
        .Key("visibleOnCard", "false keeps the command off the cards on a phone.", KeyValue.Rule)
        .Key("text", "The name of the command.")
        .Key("title", "The name of the command.")
        .Key("iconProps", "The icon of the command.", Icon)
        .Key("data", "Settings for the command, such as order.", KeyValue.Any)
        .Key("roles", "Which roles see the command.", Roles)
        .Key("workflow", "The name of a workflow, or an object with actions.",
            new ManifestShape("commandWorkflow", "What the command does.").Key("actions", "The steps of the command, by name.", Actions), KeyValue.Text)
        .Key("locale", "The name in other languages.", KeyValue.Any);

    public static readonly ManifestShape Ribbon = ManifestShape
        .MapOf("ribbon", "The commands, by name. new, save and delete are there already.", Command);

    private static readonly ManifestShape Column = new("layoutColumn", "A column.");

    public static readonly ManifestShape Section = new ManifestShape("section", "A section.")
        .Key("title", "The heading of the section.")
        .Key("locale", "The heading in other languages.", KeyValue.Any)
        .Key("visible", RuleOrFlag, KeyValue.Rule)
        .Key("columns", "Columns within the section, for a finer grid.", ManifestShape.MapOf("innerColumns", "Columns within a section.", Column))
        .Key("control", "The name of a panel of your own.", KeyValue.Text | KeyValue.Any)
        .Key("html", "A text, which may have expressions in it.")
        .Key("uiSchema", "How the questions in schema are shown.", KeyValue.Any)
        .Key("schema", "Questions that are not attributes, as a JSON schema.", KeyValue.Any)
        .Key("logicalName", "The name that keeps the answers to schema together.")
        .Key("form", "A form that exists already.", KeyValue.Text | KeyValue.Any)
        .Key("styles", "Settings for the look.", KeyValue.Any);

    public static readonly ManifestShape Field = new ManifestShape("formField", "How an attribute is shown on one form.")
        .Key("tab", "The key of the tab in the layout.")
        .Key("column", "The key of the column in the tab.")
        .Key("section", "The key of the section in the column.")
        .Key("displayName", "Another label than the attribute has.")
        .Key("label", "false for no label, or a text with an expression in it.", KeyValue.Rule)
        .Key("searchForLabel", "Another text in the search box of a lookup.", KeyValue.Any)
        .Key("visible", RuleOrFlag, KeyValue.Rule)
        .Key("required", RuleOrFlag, KeyValue.Rule)
        .Key("readonly", RuleOrFlag, KeyValue.Rule)
        .Key("disabled", RuleOrFlag, KeyValue.Rule)
        .Key("default", "The value a new record starts with.", KeyValue.Any)
        .Key("minLength", "The lowest number of characters.", KeyValue.Number)
        .Key("rows", "The height of a text with several lines.", KeyValue.Number)
        .Key("control", "The name of a control of your own.", KeyValue.Text | KeyValue.Any)
        .Key("dependant", "The key of a yes/no attribute. The field is shown while the answer is yes.")
        .Key("radio_group", "Yes/no fields with the same name here turn each other off.")
        .Key("filter", "For a lookup: which records it offers, in OData with logical names.")
        .Key("query", "What is asked for, for a lookup.", KeyValue.Any)
        .Key("entityName", "The entity of the field, when it is another.")
        .Key("disableCreate", "true takes away 'new record' from a lookup.", KeyValue.Flag)
        .Key("roles", "Which roles see the field on this form.", Roles)
        .Key("styles", "Settings for the look.", KeyValue.Any)
        .Key("schema", "A JSON schema for the value.", KeyValue.Any)
        .Key("uiSchema", "How the parts of schema are shown.", KeyValue.Any)
        .Key("locale", "The label in other languages.", KeyValue.Any);

    private static readonly ManifestShape Columns = ManifestShape.MapOf("layoutColumns", "The columns, by a key you choose.", Column);

    public static readonly ManifestShape Tab = new ManifestShape("tab", "A tab of a form.")
        .Key("title", "The name on the tab.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("columns", "The columns of the tab.", Columns)
        .Key("control", "The name of a panel of your own that fills the tab.", KeyValue.Text | KeyValue.Any)
        .Key("visible", RuleOrFlag, KeyValue.Rule)
        .Key("visibleOnCreate", "false leaves the tab out until the record has been saved once.", KeyValue.Rule)
        .Key("ribbon", "Commands that are shown while the tab is open.", Ribbon);

    private static readonly ManifestShape Button = new ManifestShape("button", "A button of a dialog.")
        .Key("text", "The text on the button.");

    public static readonly ManifestShape Form = new ManifestShape("form", "A form.")
        .Key("type", "Main for a page, Modal for a dialog, QuickCreate for the small form beside a list.", KeyValue.Text, FormTypes)
        .Key("name", "The name of the form, for lists of related records.")
        .Key("title", "The name of the form where one chooses between several.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("ribbon", "The commands of the form.", Ribbon)
        .Key("buttons", "The buttons of a dialog.", new ManifestShape("buttons", "The buttons of a dialog.")
            .Key("save", "The button that saves.", Button)
            .Key("cancel", "The button that closes.", Button))
        .Key("query", "What is asked for with the record.", KeyValue.Any)
        .Key("scripts", "Functions of your own.", new ManifestShape("scripts", "The names of functions of your own.")
            .Key("onInit", "Runs when the form opens.", KeyValue.Text | KeyValue.Any)
            .Key("preSave", "Runs before a save and can stop it.", KeyValue.Text | KeyValue.Any))
        .Key("layout", "The tabs, columns and sections.", new ManifestShape("layout", "The tabs, columns and sections.")
            .Key("tabs", "The tabs, by a key you choose.", ManifestShape.MapOf("tabs", "The tabs of a form.", Tab)))
        .Key("columns", "The attributes on the form, by key, each with its place.",
            ManifestShape.MapOf("formFields", "The attributes on the form.", Field));

    public static readonly ManifestShape ViewColumn = new ManifestShape("viewColumn", "A column of a list.")
        .Key("displayName", "Another name for the column in this view.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("sorted", "How the list is sorted from the start.", KeyValue.Text, SortWords)
        .Key("visible", "false leaves the column out.", KeyValue.Rule)
        .Key("iconName", "An icon in the head of the column.")
        .Key("control", "The name of a cell of your own.", KeyValue.Text | KeyValue.Any)
        .Key("roles", "Which roles see the column.", Roles)
        .Key("useAsCardTitle", "true makes it the heading of the card on a phone.", KeyValue.Flag)
        .Key("useAsCardSubtitle", "true puts it below the heading of the card.", KeyValue.Flag);

    public static readonly ManifestShape View = new ManifestShape("view", "A list of records.")
        .Key("title", "The name of the view.")
        .Key("type", "The name of a view of your own that takes the whole place of the list.")
        .Key("control", "The name of a view of your own.", KeyValue.Text | KeyValue.Any)
        .Key("mobile", "true turns the rows into cards where there is little room.", KeyValue.Flag | KeyValue.Any)
        .Key("roles", "Which roles see the view.", Roles)
        .Key("ribbon", "The commands of the list.", Ribbon)
        .Key("selection", "false takes away the boxes for choosing rows.", KeyValue.Flag)
        .Key("filter", "Which records are shown, in OData with logical names.")
        .Key("paging", "false shows all records at once.", new ManifestShape("paging", "The pages of a list.")
            .Key("enabled", "false shows all records at once.", KeyValue.Flag)
            .Key("pageSize", "The number of rows on a page.", KeyValue.Number), KeyValue.Flag)
        .Key("cardIcon", "An icon on the card.", KeyValue.Any)
        .Key("columns", "The attributes that are shown, by key. Customer/City reaches through a lookup.",
            ManifestShape.MapOf("viewColumns", "The columns of a list.", ViewColumn));

    private static readonly ManifestShape Transition = new ManifestShape("transition", "What runs between two steps.")
        .Key("workflow", "The name of a workflow.")
        .Key("message", "What the user sees meanwhile.", new ManifestShape("message", "A message.")
            .Key("title", "The heading of the message.")
            .Key("message", "The message."));

    private static readonly ManifestShape WizardTab = new ManifestShape("wizardStep", "A step of a wizard.")
        .Key("title", "The name of the step.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("visible", RuleOrFlag, KeyValue.Rule)
        .Key("columns", "The columns of the step.", Columns)
        .Key("control", "The name of a panel of your own that fills the step.", KeyValue.Text | KeyValue.Any)
        .Key("onTransitionIn", "Runs when the step opens.", Transition)
        .Key("onTransitionOut", "Runs when the user goes on.", Transition)
        .Key("actions", "The buttons of the step.", ManifestShape.MapOf("wizardButtons", "The buttons of a step.",
            new ManifestShape("wizardButton", "A button of a step.")
                .Key("text", "The text on the button.")
                .Key("locale", "The text in other languages.", KeyValue.Any)
                .Key("workflow", "The name of a workflow.")));

    public static readonly ManifestShape Wizard = new ManifestShape("wizard", "Asks for the fields of a record step by step.")
        .Key("title", "The name of the wizard.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("triggers", "What opens the wizard.", ManifestShape.MapOf("triggers", "What opens the wizard.",
            new ManifestShape("trigger", "Opens the wizard.")
                .Key("ribbon", "NEW opens the wizard with the button New. An object gives a button of its own.", Command, KeyValue.Text, "NEW")
                .Key("form", "The form the wizard belongs to.")
                .Key("visibleForForms", "false keeps the button off the page of a record.", KeyValue.Flag)))
        .Key("tabs", "The steps, in order.", ManifestShape.MapOf("wizardSteps", "The steps of a wizard.", WizardTab));

    private static readonly ManifestShape Cascade = new ManifestShape("cascade", "What happens to the records that point at a record.")
        .Key("delete", "When the record is deleted.", KeyValue.Text, CascadeWords)
        .Key("update", "When the key of the record changes.", KeyValue.Text, CascadeWords);

    public static readonly ManifestShape LookupForm = new ManifestShape("lookupForm", "Where the records are listed on a form of the entity the lookup points at.")
        .Key("type", "Main for a list on the form. Modal for the dialog for a new record.", KeyValue.Text, FormTypes)
        .Key("name", "The name of the form.")
        .Key("title", "The heading of the list.")
        .Key("tab", "The key of the tab in that form.")
        .Key("column", "The key of the column in that form.")
        .Key("section", "The key of the section in that form.")
        .Key("view", "The key of the view that gives the columns.")
        .Key("filter", "OData that is added, with logical names.")
        .Key("ribbon", "The commands of the list.", Ribbon);

    private static readonly ManifestShape Option = new ManifestShape("option", "One option of a choice.")
        .Key("value", "The number that is stored.", KeyValue.Number)
        .Key("text", "The name of the option.")
        .Key("displayName", "The name of the option.")
        .Key("description", "A description of the option.")
        .Key("state", "The state the option belongs to.", KeyValue.Number | KeyValue.Any)
        .Key("options", "Options below this one.", KeyValue.Any)
        .Key("locale", "The name in other languages.", KeyValue.Any);

    public static readonly ManifestShape AttributeType = new ManifestShape("type", "The type of an attribute and its settings.")
        .Key("type", "The name of the type.", KeyValue.Text, OfferedTypes)
        .Key("required", "true asks for a value on the form and in the database.", KeyValue.Flag)
        .Key("format", "What kind of text it is.", KeyValue.Text, "email", "phone", "url", "html")
        .Key("minLength", "The lowest number of characters.", KeyValue.Number)
        .Key("maxLength", "The highest number of characters.", KeyValue.Number)
        .Key("minimum", "The lowest number.", KeyValue.Number)
        .Key("maximum", "The highest number.", KeyValue.Number)
        .Key("exclusiveMinimum", "Numbers must be higher than this.", KeyValue.Number)
        .Key("exclusiveMaximum", "Numbers must be lower than this.", KeyValue.Number)
        .Key("decimals", "How many decimals are shown.", KeyValue.Number)
        .Key("sql", "The size of a decimal in the database.", new ManifestShape("sql", "The size of a decimal in the database.")
            .Key("precision", "The number of digits in all.", KeyValue.Number)
            .Key("scale", "The number of digits after the point.", KeyValue.Number))
        .Key("name", "The name of the choice, or of the table a type makes.")
        .Key("pluralName", "The name for more than one, for the table of choices.")
        .Key("logicalName", "The name in the API, for choices.")
        .Key("schemaName", "The name in the classes, for choices.")
        .Key("collectionSchemaName", "The name of the table, for choices.")
        .Key("options", "The options with the number that is stored for each.",
            ManifestShape.MapOf("options", "The options of a choice.", Option, KeyValue.Number))
        .Key("referenceType", "The key of the entity a lookup points at.")
        .Key("referenceTypes", "The keys of the entities a polylookup can point at.", KeyValue.Texts)
        .Key("inline", "true makes one lookup for each entity in referenceTypes.", KeyValue.Flag)
        .Key("split", "true makes one table for each entity in referenceTypes.", KeyValue.Flag)
        .Key("reverse", "true adds a lookup back.", KeyValue.Flag)
        .Key("forms", "Forms of the entity the lookup points at.", ManifestShape.MapOf("lookupForms", "Forms of the entity a lookup points at.", LookupForm))
        .Key("filter", "Which records a lookup offers, in OData with logical names.")
        .Key("foreignKey", "The foreign key. It is made for you.", KeyValue.Any)
        .Key("cascade", "What happens when the record a lookup points at is deleted.", Cascade)
        .Key("index", "The index of a lookup.", new ManifestShape("index", "An index.")
            .Key("unique", "true allows each value once.", KeyValue.Flag)
            .Key("name", "The name of the index."), KeyValue.Flag);

    public static readonly ManifestShape Validation = new ManifestShape("validationRule", "A warning at a field.")
        .Key("type", "Always warning.", KeyValue.Text, "warning")
        .Key("isValid", "An expression that is true when all is well.", KeyValue.Rule)
        .Key("message", "The warning. It may have expressions in it.")
        .Key("messageCode", "The key of the warning in errorMessages.")
        .Key("messageArgs", "The values for {0}, {1} and so on.", KeyValue.Any)
        .Key("expression", "An expression of the earlier kind of rule.")
        .Key("error", "The message of the earlier kind of rule.", KeyValue.Any);

    public static readonly ManifestShape Attribute = new ManifestShape("attribute", "An attribute of an entity: a column in the table and a field on the form.")
        .Key("type", "The type, as a name or as an object with settings.", AttributeType, KeyValue.Text, OfferedTypes)
        .Key("isPrimaryField", "true makes it the name of a record. One attribute of each entity has it.", KeyValue.Flag)
        .Key("isPrimaryKey", "true makes it the key of the table. Without it, Id is made for you.", KeyValue.Flag)
        .Key("isRowVersion", "true makes it the version of the row, for changes at the same time.", KeyValue.Flag)
        .Key("isRequired", "Write required inside type instead.", KeyValue.Flag)
        .Key("displayName", "The name on the form. Without it, the key is shown.")
        .Key("schemaName", "The name of the column.")
        .Key("logicalName", "The name in the API and in filters.")
        .Key("description", "A help text at the field.")
        .Key("default", "The value a new record starts with.", KeyValue.Any)
        .Key("readonly", RuleOrFlag, KeyValue.Rule)
        .Key("system", "true marks an attribute of the framework.", KeyValue.Flag)
        .Key("metadataOnly", "true makes no column.", KeyValue.Flag)
        .Key("iconName", "An icon in the head of the column.")
        .Key("validation", "Warnings that do not stop a save, by a key you choose.",
            ManifestShape.MapOf("validation", "Warnings that do not stop a save.", Validation))
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("moduleSource", "The file it comes from. It is written for you.")
        .Key("moduleLocation", "Where in the file it comes from. It is written for you.");

    public static readonly ManifestShape Entity = new ManifestShape("entity", "A kind of record: a table, a list and a page.")
        .Key("pluralName", "The name for more than one. It becomes the name of the table.")
        .Key("displayName", "The name that is shown. Without it, the key is shown.")
        .Key("schemaName", "The name of the class.")
        .Key("logicalName", "The name in the API.")
        .Key("collectionSchemaName", "The name of the table.")
        .Key("schema", "The schema of the table in the database.")
        .Key("description", "What the entity is for.")
        .Key("abstract", "true makes it a base for other entities only.", KeyValue.Flag)
        .Key("external", "true makes no table, as it is made elsewhere.", KeyValue.Flag)
        .Key("mappingStrategy", "How entities built on this one are stored.", KeyValue.Text, "TPT", "TPC")
        .Key("TPT", "The key of the entity this one is built on, with a table for what they share.")
        .Key("TPC", "The key of the entity this one is built on, with all in its own table.")
        .Key("attributes", "The attributes, by the name people see.", ManifestShape.MapOf("attributes", "The attributes of an entity.", Attribute))
        .Key("keys", "Unique keys and indexes, by name.",
            ManifestShape.MapOf("keys", "Unique keys and indexes.",
                new ManifestShape("key", "A list of attributes is a unique key.")
                    .Key("columns", "The keys of the attributes.", KeyValue.Texts)
                    .Key("unique", "false makes an index only.", KeyValue.Flag), KeyValue.Texts))
        .Key("sitemap", "The place in the navigation.", Sitemap)
        .Key("forms", "The forms, by a key you choose. The first one opens.", ManifestShape.MapOf("forms", "The forms of an entity.", Form))
        .Key("views", "The lists, by a key you choose. The first one opens.", ManifestShape.MapOf("views", "The views of an entity.", View))
        .Key("wizards", "The wizards, by a key you choose.", ManifestShape.MapOf("wizards", "The wizards of an entity.", Wizard))
        .Key("control", "The name of a view of your own.", KeyValue.Text | KeyValue.Any)
        .Key("validation", "Warnings that do not stop a save.", KeyValue.Any)
        .Key("locale", "The names in other languages.", KeyValue.Any)
        .Key("moduleSource", "The file it comes from. It is written for you.")
        .Key("moduleLocation", "Where in the file it comes from. It is written for you.");

    private static readonly ManifestShape AppGroup = new ManifestShape("appGroup", "A group in the navigation.")
        .Key("title", "The name of the group.")
        .Key("order", "The place of the group.", KeyValue.Number)
        .Key("locale", "The name in other languages.", KeyValue.Any);

    public static readonly ManifestShape App = new ManifestShape("app", "An app.")
        .Key("title", "The name at the top of the page.")
        .Key("description", "What the app is for.")
        .Key("locale", "The name in other languages.", KeyValue.Any)
        .Key("roles", "Which roles see the app in the list of apps.", Roles)
        .Key("sitemap", "The groups of the navigation.", new ManifestShape("appSitemap", "The groups of the navigation.")
            .Key("groups", "The groups, by the key used in sitemap of an entity.", ManifestShape.MapOf("appGroups", "The groups of the navigation.", AppGroup))
            .Key("areas", "Settings for the areas.", KeyValue.Any));

    public static readonly ManifestShape Dashboard = new ManifestShape("dashboard", "A page you draw yourself.")
        .Key("displayName", "The name of the dashboard.")
        .Key("title", "The name of the dashboard.")
        .Key("control", "The name of the panel. Without it, the panel has the key of the dashboard.", KeyValue.Text | KeyValue.Any)
        .Key("sitemap", "The place in the navigation.", Sitemap)
        .Key("roles", "Which roles see the dashboard.", Roles)
        .Key("locale", "The name in other languages.", KeyValue.Any);

    public static readonly ManifestShape Manifest = new ManifestShape("manifest", "The model of an app: its records, forms and lists.")
        .Key("$schema", "The JSON schema an editor uses to help you.")
        .Key("version", "The version of the model, such as 1.0.0. Tables are changed when it is raised.")
        .Key("apps", "The apps, by key.", ManifestShape.MapOf("apps", "The apps.", App))
        .Key("entities", "The entities, by the name people see.", ManifestShape.MapOf("entities", "The entities.", Entity))
        .Key("dashboards", "The dashboards, by key.", ManifestShape.MapOf("dashboards", "The dashboards.", Dashboard))
        .Key("variables", "Parts to use in several places, with [variables('name')].", KeyValue.Any)
        .Key("localization", "Other words than those that are built in.", KeyValue.Any)
        .Key("errorMessages", "Messages by language and code.", KeyValue.Any)
        .Key("config", "Settings the app reads.", KeyValue.Any)
        .Key("controls", "The control every attribute of a type gets on forms.", KeyValue.Any);

    static ManifestKeys()
    {
        // A column has sections, and a section can have columns.
        Column.Key("sections", "The sections of the column.", ManifestShape.MapOf("sections", "The sections of a column.", Section));
        Column.Key("title", "The name of the column.");
        Column.Key("visible", RuleOrFlag, KeyValue.Rule);
        Column.Key("locale", "The name in other languages.", KeyValue.Any);
        Section.Key("fields", "The attributes of the section, in a wizard.",
            ManifestShape.MapOf("wizardFields", "The attributes of a section in a wizard.", Field));
    }
}
