namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    private nint screen, provider;

    private void ApplyTheme()
    {
        screen = N.gtk_widget_get_screen(Handle);
        provider = N.gtk_css_provider_new();
        if (N.gtk_css_provider_load_from_data(provider, Css, -1, 0) != 0)
            N.gtk_style_context_add_provider_for_screen(screen, provider, 600);
    }

    // Scope every rule to Studio. The transparent desktop window and tray
    // menus can share this screen without inheriting the paper background.
    private const string Css = """
        #moss-studio, #moss-studio viewport, #moss-studio stack,
        #moss-studio flowbox, #moss-studio flowboxchild {
            background-color: #fffcf4;
            color: #263b32;
        }
        #moss-studio .brand, #moss-studio .name, #moss-studio .section {
            color: #244234;
            font-family: Georgia, "Liberation Serif", serif;
            font-weight: bold;
            font-size: 1.55em;
        }
        #moss-studio .brand { font-size: 2em; }
        #moss-studio .name { font-size: 2.45em; }
        #moss-studio .sky { background-color: #f1f0d1; color: #263b32; padding-top: 22px; }
        #moss-studio .preview { background-color: #244234; color: #fffcf4; }
        #moss-studio .hint { color: #e2eed3; }
        #moss-studio .muted { color: #55624e; }
        #moss-studio .value { color: #407148; font-weight: bold; }
        #moss-studio .footer { border-top: 1px solid #e0deca; padding-top: 12px; }
        #moss-studio button {
            color: #244234;
            background-image: none;
            background-color: #f6f3e6;
            text-shadow: none;
            box-shadow: none;
            font-weight: bold;
            border: 1px solid #d3d7bd;
            border-radius: 9px;
            padding: 6px 12px;
            min-height: 22px;
            min-width: 14px;
        }
        #moss-studio .sections button { padding: 9px 8px; }
        #moss-studio entry, #moss-studio textview, #moss-studio textview text {
            background-image: none; background-color: #fffefb; color: #263b32; caret-color: #244234;
        }
        #moss-studio entry, #moss-studio textview {
            border: 1px solid #a6b298; border-radius: 8px; padding: 5px 9px; box-shadow: none;
        }
        #moss-studio entry:focus, #moss-studio textview:focus {
            border-color: #407148; box-shadow: inset 0 0 0 1px #407148;
        }
        #moss-studio .report { background-color: #f4f5e6; padding: 5px 12px 9px; border-radius: 10px; }
        #moss-studio .report checkbutton { font-weight: bold; padding-left: 0; }
        #moss-studio .groups button { padding: 5px 7px; }
        #moss-studio button:hover { background-color: #e7efd2; border-color: #719664; }
        #moss-studio button:checked, #moss-studio button.primary {
            background-color: #244234; color: #fffcf4; border-color: #244234;
        }
        #moss-studio button.primary:hover { background-color: #407148; }
        #moss-studio button.portrait { background-color: #faf7ed; padding: 5px 3px 8px; border-radius: 13px; }
        #moss-studio button.portrait:hover { background-color: #f0f3d9; }
        #moss-studio button.portrait:checked {
            color: #244234; background-color: #e7f1cc;
            border-color: #407148; box-shadow: inset 0 0 0 1px #407148;
        }
        #moss-studio .preview button { background-color: #345642; color: #fffcf4; border-color: #719664; }
        #moss-studio .preview button:hover { background-color: #407148; }
        #moss-studio .preview button.primary { background-color: #d8eb9e; color: #244234; }
        #moss-studio .preview button.primary:hover { background-color: #fffcf4; }
        #moss-studio checkbutton { color: #244234; padding: 4px; }
        #moss-studio check:checked, #moss-studio scale highlight {
            color: #fffcf4; background-image: none; background-color: #407148; border-color: #407148;
        }
        #moss-studio button:disabled, #moss-studio checkbutton:disabled { color: #767b6e; }
        #moss-studio button:focus, #moss-studio checkbutton:focus, #moss-studio scale:focus {
            outline: 2px solid #b07222; outline-offset: -3px;
        }
        """;
}
