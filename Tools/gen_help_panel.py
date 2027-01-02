"""Generates the F1 Help panel (keyboard diagram) and the key-color properties of HelpVM.
Run from the repo root:  python tools/gen_help_panel.py"""
import os
SRC = os.path.join("src", "BannerlordSceneToolkit", "MaterialSwapTool", "GUI")
U = 44          # one key unit incl. 4 px gap
# (engine key name or None for a gap / "#Label" for a dead modifier key, label, width in units)
G = lambda w: (None, "", w)
def K(name, label=None, w=1): return (name, label if label is not None else name, w)
def M(label, w): return ("#", label, w)
ROWS = [
 [K("Escape", "Esc"), G(1)] + [K(f"F{i}") for i in range(1, 5)] + [G(.5)] + [K(f"F{i}") for i in range(5, 9)] + [G(.5)] + [K(f"F{i}") for i in range(9, 13)] + [G(.5), G(3), G(.5), G(4)],
 [K("Tilde", "`")] + [K(f"D{i}", str(i)) for i in (1, 2, 3, 4, 5, 6, 7, 8, 9, 0)] + [K("Minus", "-"), K("Equals", "="), K("BackSpace", "Bksp", 2), G(.5), K("Insert", "Ins"), K("Home"), K("PageUp", "PgUp"), G(.5), K("NumLock", "Num"), K("NumpadSlash", "/"), K("NumpadMultiply", "x"), K("NumpadMinus", "-")],
 [K("Tab", "Tab", 1.5)] + [K(c) for c in "QWERTYUIOP"] + [K("OpenBraces", "["), K("CloseBraces", "]"), K("BackSlash", "\\", 1.5), G(.5), K("Delete", "Del"), K("End"), K("PageDown", "PgDn"), G(.5), K("Numpad7", "7"), K("Numpad8", "8"), K("Numpad9", "9"), K("NumpadPlus", "+")],
 [K("CapsLock", "Caps", 1.75)] + [K(c) for c in "ASDFGHJKL"] + [K("SemiColon", ";"), K("Apostrophe", "'"), K("Enter", "Enter", 2.25), G(.5), G(3), G(.5), K("Numpad4", "4"), K("Numpad5", "5"), K("Numpad6", "6"), G(1)],
 [M("Shift", 2.25)] + [K(c) for c in "ZXCVBNM"] + [K("Comma", ","), K("Period", "."), K("Slash", "/"), M("Shift", 2.75), G(.5), G(1), K("Up"), G(1), G(.5), K("Numpad1", "1"), K("Numpad2", "2"), K("Numpad3", "3"), K("NumpadEnter", "Ent")],
 [M("Ctrl", 1.5), G(1.25), M("Alt", 1.25), K("Space", "Space", 6), M("Alt", 1.25), G(2.25), M("Ctrl", 1.5), G(.5), K("Left"), K("Down"), K("Right"), G(.5), K("Numpad0", "0", 2), K("NumpadPeriod", "."), G(1)],
]
def esc(s): return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")
names = []
def key_xml(name, label, w):
    px = int(round(w * U - 4))
    if name is None:
        return f'<Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="{px}" SuggestedHeight="40" MarginRight="4" DoNotAcceptEvents="true" />'
    if name == "#":
        return (f'<Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="{px}" SuggestedHeight="40" MarginRight="4" Sprite="BlankWhiteSquare_9" Color="#1c1c1cFF" DoNotAcceptEvents="true">'
                f'<Children><TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="{esc(label)}" Brush="Popup.Description.Text" Brush.FontSize="15" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" /></Children></Widget>')
    names.append(name)
    return (f'<ButtonWidget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="{px}" SuggestedHeight="40" MarginRight="4" Brush="Popup.Done.Button.NineGrid" Color="@KC_{name}" Command.Click="ExecuteKey" CommandParameter.Click="{name}">'
            f'<Children><TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="{esc(label)}" Brush="Popup.Button.Text" Brush.FontSize="16" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" /></Children></ButtonWidget>')
rows_xml = ""
for r in ROWS:
    rows_xml += '                <ListPanel WidthSizePolicy="CoverChildren" HeightSizePolicy="Fixed" SuggestedHeight="40" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginBottom="4" HorizontalAlignment="Center">\n                  <Children>\n'
    for k in r: rows_xml += "                    " + key_xml(*k) + "\n"
    rows_xml += "                  </Children>\n                </ListPanel>\n"
def btn(text, cmd, width, color=None, param=None, hint=None, cancel=False):
    c = f' Color="{color}"' if color else ""
    p = f' CommandParameter.Click="{param}"' if param is not None else ""
    h = f'<TextWidget Id="Hint" IsVisible="false" DoNotAcceptEvents="true" Text="{esc(hint)}" />' if hint else ""
    brush = "Popup.Cancel.Button.NineGrid" if cancel else "Popup.Done.Button.NineGrid"
    return (f'<ButtonWidget WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="{width}" Brush="{brush}"{c} Command.Click="{cmd}"{p} MarginRight="6">'
            f'<Children><TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="{esc(text)}" Brush="Popup.Button.Text" Brush.FontSize="18" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" />{h}</Children></ButtonWidget>')
def legend(color, text, w):
    return (f'<Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="18" SuggestedHeight="18" VerticalAlignment="Center" Sprite="BlankWhiteSquare_9" Color="{color}" MarginRight="6" DoNotAcceptEvents="true" />'
            f'<TextWidget WidthSizePolicy="Fixed" SuggestedWidth="{w}" HeightSizePolicy="StretchToParent" Text="{esc(text)}" Brush="Popup.Description.Text" Brush.FontSize="16" HorizontalAlignment="Left" VerticalAlignment="Center" DoNotAcceptEvents="true" />')
layers = [("", "Plain"), ("C", "Ctrl"), ("S", "Shift"), ("CS", "Ctrl+Shift"), ("A", "Alt"), ("CA", "Ctrl+Alt"), ("SA", "Shift+Alt"), ("CSA", "Ctrl+Shift+Alt")]
layer_btns = "\n                    ".join(btn(lbl, "ExecuteLayer", 118, f"@LC_{p or 'N'}", p or "N") for p, lbl in layers)
links = [
 ("Toolkit documentation", "ExecuteOpenDocs", "The toolkit's own documentation panel: every tool and shortcut explained."),
 ("Technical docs", "ExecuteOpenTechDocs", "How the toolkit works inside and what was found out about the editor."),
 ("Shortcut on/off switches", "ExecuteOpenSwitches", "The switches that turn the optional shortcuts on and off."),
 ("Toolkit on GitHub", "ExecuteOpenGithub", "Opens the Scene Toolkit page in your browser: README, releases, changelog."),
 ("Map-making guides", "ExecuteOpenGuides", "Opens the guides folder of the toolkit repository in your browser."),
 ("Editor shortcuts (official)", "ExecuteOpenNativeKeys", "Opens TaleWorlds' own list of scene editor shortcuts in your browser."),
 ("Official modding docs", "ExecuteOpenModDocs", "Opens moddocs.bannerlord.com in your browser."),
 ("Community modding wiki", "ExecuteOpenWiki", "Opens docs.bannerlordmodding.lt in your browser."),
]
link_rows = ""
for text, cmd, hint in links:
    link_rows += f'''                <ListPanel WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="38" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginBottom="8">
                  <Children>
                    {btn(text, cmd, 300, "#3ba1c9FF", hint=hint)}
                    <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="{esc(hint)}" Brush="Popup.Description.Text" Brush.FontSize="17" HorizontalAlignment="Left" VerticalAlignment="Center" DoNotAcceptEvents="true" />
                  </Children>
                </ListPanel>
'''
xml = f'''<Prefab>
  <!-- GENERATED by tools/gen_help_panel.py - edit the generator, not this file. -->
  <Window>
    <Widget Id="PanelRoot" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="1100" SuggestedHeight="700" HorizontalAlignment="Center" VerticalAlignment="Center">
      <Children>
        <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Sprite="StdAssets\\Popup\\canvas" IsEnabled="false" />
        <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Sprite="StdAssets\\Popup\\canvas_gradient" IsEnabled="false" />
        <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Sprite="frame_9" ExtendLeft="18" ExtendTop="18" ExtendRight="18" ExtendBottom="18" IsEnabled="false" />

        <ListPanel WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" StackLayout.LayoutMethod="VerticalTopToBottom" MarginLeft="24" MarginRight="24" MarginTop="18" MarginBottom="18" DoNotAcceptEvents="true">
          <Children>
            <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="34" MarginBottom="6" Command.MouseDown="ExecuteDragStart">
              <Children>
                <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="Scene Toolkit Help" Brush="Popup.Title.Text" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" />
              </Children>
            </Widget>

            <ListPanel WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="36" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginBottom="10">
              <Children>
                {btn("Keyboard", "ExecuteTab", 170, "@TabKeyboardColor", "0")}
                {btn("Shortcut list", "ExecuteTab", 170, "@TabListColor", "1")}
                {btn("Help and links", "ExecuteTab", 170, "@TabHelpColor", "2")}
                <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" DoNotAcceptEvents="true" />
                {btn("Editor keys", "ExecuteToggleNative", 190, "@ShowNativeColor", hint="Shortcut list tab: also list the editor's own keys (display only).").replace('Text="Editor keys"', 'Text="@ShowNativeText"')}
                {btn("Reset all keys", "ExecuteResetAll", 150, "#c98a3bFF", hint="Put every toolkit shortcut back on its default key.")}
                {btn("Close", "ExecuteClose", 100, "#c9484eFF", cancel=True)}
              </Children>
            </ListPanel>

            <!-- ============ Keyboard ============ -->
            <ListPanel IsVisible="@IsKeyboardTab" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" StackLayout.LayoutMethod="VerticalTopToBottom" DoNotAcceptEvents="true">
              <Children>
                <ListPanel WidthSizePolicy="CoverChildren" HeightSizePolicy="Fixed" SuggestedHeight="34" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginBottom="8" HorizontalAlignment="Center">
                  <Children>
                    {layer_btns}
                  </Children>
                </ListPanel>
                <ListPanel WidthSizePolicy="CoverChildren" HeightSizePolicy="Fixed" SuggestedHeight="24" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginBottom="10" HorizontalAlignment="Center">
                  <Children>
                    {legend("#4fb96aFF", "Toolkit", 90)}{legend("#3b78c9FF", "Editor", 80)}{legend("#c9484eFF", "Both (clash)", 130)}{legend("#55585cFF", "Free", 70)}{legend("#e0b040FF", "Selected", 100)}
                    <TextWidget WidthSizePolicy="Fixed" SuggestedWidth="330" HeightSizePolicy="StretchToParent" Text="Pick a modifier row above, then click a key." Brush="Popup.Description.Text" Brush.FontSize="16" HorizontalAlignment="Left" VerticalAlignment="Center" DoNotAcceptEvents="true" />
                  </Children>
                </ListPanel>
{rows_xml}                <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="@DetailText" Brush="Popup.Description.Text" Brush.FontSize="18" HorizontalAlignment="Left" VerticalAlignment="Top" CanBreakWords="true" MarginTop="10" DoNotAcceptEvents="true" />
              </Children>
            </ListPanel>

            <!-- ============ Shortcut list ============ -->
            <Widget IsVisible="@IsListTab" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" MarginBottom="6">
              <Children>
                <ScrollablePanel Id="BindScrollablePanel" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" MarginRight="14" AutoHideScrollBars="true" ClipRect="BindClipRect" InnerPanel="BindClipRect\\BindListPanel" VerticalScrollbar="..\\BindScrollbar">
                  <Children>
                    <Widget Id="BindClipRect" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" ClipContents="true">
                      <Children>
                        <ListPanel Id="BindListPanel" DataSource="{{Bindings}}" WidthSizePolicy="StretchToParent" HeightSizePolicy="CoverChildren" StackLayout.LayoutMethod="VerticalTopToBottom" ClipContents="true">
                          <ItemTemplate>
                            <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="40" Sprite="BlankWhiteSquare_9" Color="#00000055" MarginBottom="4">
                              <Children>
                                <ListPanel WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" StackLayout.LayoutMethod="HorizontalLeftToRight" MarginLeft="8" MarginRight="8" MarginTop="4" MarginBottom="4">
                                  <Children>
                                    <TextWidget WidthSizePolicy="Fixed" SuggestedWidth="110" HeightSizePolicy="StretchToParent" Text="@Tool" Brush="Popup.Description.Text" Brush.FontSize="16" HorizontalAlignment="Left" VerticalAlignment="Center" DoNotAcceptEvents="true" />
                                    <TextWidget WidthSizePolicy="Fixed" SuggestedWidth="190" HeightSizePolicy="StretchToParent" Text="@Title" Brush="Popup.Description.Text" Brush.FontSize="18" HorizontalAlignment="Left" VerticalAlignment="Center" DoNotAcceptEvents="true" />
                                    <ButtonWidget WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="210" Brush="Popup.Done.Button.NineGrid" Color="@ComboColor" Command.Click="ExecuteRebind" MarginRight="6">
                                      <Children><TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="@ComboText" Brush="Popup.Button.Text" Brush.FontSize="17" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" /><TextWidget Id="Hint" IsVisible="false" DoNotAcceptEvents="true" Text="Click, then press the new key combination. Esc cancels. Grey ones are fixed and cannot be changed here." /></Children>
                                    </ButtonWidget>
                                    <ButtonWidget IsVisible="@CanReset" WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="70" Brush="Popup.Cancel.Button.NineGrid" Color="#c98a3bFF" Command.Click="ExecuteReset" MarginRight="8">
                                      <Children><TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="Reset" Brush="Popup.Button.Text" Brush.FontSize="16" HorizontalAlignment="Center" VerticalAlignment="Center" DoNotAcceptEvents="true" /></Children>
                                    </ButtonWidget>
                                    <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Text="@Description" Brush="Popup.Description.Text" Brush.FontSize="15" HorizontalAlignment="Left" VerticalAlignment="Center" CanBreakWords="true" DoNotAcceptEvents="true" />
                                  </Children>
                                </ListPanel>
                              </Children>
                            </Widget>
                          </ItemTemplate>
                        </ListPanel>
                      </Children>
                    </Widget>
                  </Children>
                </ScrollablePanel>
                <ScrollbarWidget Id="BindScrollbar" WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="8" HorizontalAlignment="Right" AlignmentAxis="Vertical" Handle="BindScrollbarHandle" MaxValue="100" MinValue="0">
                  <Children>
                    <Widget WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="4" HorizontalAlignment="Center" Sprite="BlankWhiteSquare_9" AlphaFactor="0.2" Color="#5a4033FF" />
                    <ImageWidget Id="BindScrollbarHandle" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="8" SuggestedHeight="10" HorizontalAlignment="Center" Brush="FaceGen.Scrollbar.Handle" />
                  </Children>
                </ScrollbarWidget>
              </Children>
            </Widget>

            <!-- ============ Help ============ -->
            <ListPanel IsVisible="@IsHelpTab" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" StackLayout.LayoutMethod="VerticalTopToBottom" DoNotAcceptEvents="true">
              <Children>
                <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="60" Text="@HelpIntroText" Brush="Popup.Description.Text" Brush.FontSize="18" HorizontalAlignment="Left" VerticalAlignment="Center" CanBreakWords="true" MarginBottom="10" DoNotAcceptEvents="true" />
{link_rows}              </Children>
            </ListPanel>

            <TextWidget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="44" Text="@StatusText" Brush="Popup.Description.Text" Brush.FontSize="18" HorizontalAlignment="Center" VerticalAlignment="Center" CanBreakWords="true" DoNotAcceptEvents="true" />
          </Children>
        </ListPanel>
      </Children>
    </Widget>
  </Window>
</Prefab>
'''
import xml.etree.ElementTree as ET
ET.fromstring(xml)
open(os.path.join(SRC, "Prefabs", "HelpPanel.xml"), "w", encoding="utf-8", newline="\n").write(xml)
props = "\n".join(f'        [DataSourceProperty] public string KC_{n} => KeyColor("{n}");' for n in names)
lprops = "\n".join(f'        [DataSourceProperty] public string LC_{p or "N"} => LayerColor("{p or "N"}");' for p, _ in layers)
cs = f'''// GENERATED by tools/gen_help_panel.py - edit the generator, not this file.
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{{
    public partial class HelpVM
    {{
        private static readonly string[] KeyNames = {{ {", ".join(f'"{n}"' for n in names)} }};
        private static readonly string[] LayerNames = {{ {", ".join(f'"{p or "N"}"' for p, _ in layers)} }};

{props}

{lprops}
    }}
}}
'''
open(os.path.join(SRC, "HelpVM.Keys.g.cs"), "w", encoding="utf-8", newline="\n").write(cs)
print("keys", len(names), "rows", [sum(k[2] for k in r) for r in ROWS])
