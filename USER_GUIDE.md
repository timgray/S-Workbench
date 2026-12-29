# Tims S+ WorkBench

## How to Use the WorkBench

User guide for version 0.4.9

Tims S+ WorkBench is a free and open source alternative to the Crestron SIMPL+ code editor for Windows for certified programmers, CSP's, Dealers only.  if you cant download crestron software, then this is useless to you. The idea is to give the SIMPL+ programmer a more modern code editor without changing how SIMPL+ modules are compiled or how they are used in a Crestron program.

WorkBench uses the actual Crestron SIMPL+ compiler and the SIMPL+ language reference that are already installed on your computer. You are still writing the same SIMPL+ code and using the same compiler. A module written in WorkBench can be opened in the Crestron editor, and an existing module can be opened in WorkBench. There is no new project file format to learn.

WorkBench is distributed under the GPL v3 license. It is an independent project, not a Crestron product, and does not replace SIMPL Windows or the SIMPL# development tools.  Do not call True Blue support about it, they dont even know it exists and will tell you to go away.   You want tech support?  this is it.  

## Getting started

### What you need

- A Windows computer capable of running the Windows x64 release. Yes windows, sorry but we cant run the cross compiler on any other platform.
- The Crestron SIMPL+ editor installed, including its cross compiler, help file and supporting libraries.
- Windows PowerShell and the already installed Crestron header generation utility if you intend to work with SIMPL# library API files.

If you downloaded the standalone release, extract it to a folder where you intend to keep the application and run `SPlusWorkbench.exe`. The standalone build includes the .NET runtime it needs. There is no installer required.

On the first run, WorkBench attempts to locate the Crestron compiler and help file. If it cannot find them, go to **Preferences > Settings > Crestron installation** and browse to the files in your existing Crestron installation.

The Crestron tools are not included with WorkBench. You still need to keep those installed even if you never open the original editor again. If you are not a dealer and dont have those,  dont ask, you can not have them.  No I will not give them to you,  I will however taunt you for asking.

### Building WorkBench from source

If you want to compile WorkBench yourself, install the .NET 10 SDK, extract the source or clone the GitHub repository, and open a command prompt in the project's root folder.

Run:

```cmd
publish.cmd
```

The script builds a self-contained Windows x64 executable in the `publish` folder. Close any running copy of that executable before publishing again, as Windows will not let the build replace an executable that is in use.

You do not need to build the application yourself just to use it.

## The WorkBench window

There are a few main areas of the application:

- **Menu bar:** File, Edit, Build, Tools, Preferences and Help.
- **Button bar:** New, Open, Save, compile target selection, Build, Rebuild, Add Category and F1 Help.
- **Editor:** The main area where you write your SIMPL+ code. Each open source file has its own tab.
- **Build Output:** The collapsible panel along the bottom of the window. This is where the compiler output and build results are displayed.
- **SIMPL# APIs:** An optional collapsible panel on the right for viewing the contents of generated SIMPL# library API files.
- **Status bar:** Displays information about the current file, cursor position and operations.

The Build Output and docked SIMPL# API panels can be resized by dragging their dividers. Both can also be collapsed when you want more room to work on your code.

## Working with source files

### Creating a new module

Use the **New** button, **File > New > Blank module**, or press **Ctrl+N** to create an empty module.

To start with some code already in place, select **File > New > From a template...** and choose a template from the list. Templates are covered later in this guide.

Save the new file with **Ctrl+S**. The Save dialog allows you to save it as a SIMPL+ module (.usp) or a SIMPL+ library (.usl).

### Opening an existing file

Select **File > Open...**, click **Open**, or press **Ctrl+O**. You can select one or more .usp or .usl files. Each file opens in a separate tab, so it is possible to have a module and the supporting SIMPL+ libraries open at the same time.

The **File > Recent files** menu keeps the last five unique files you opened, with the most recently opened file at the top. Opening a file that is already in that list moves it to the top rather than adding it a second time.

If the file is already open in WorkBench, it switches to that tab rather than opening another copy of the file.

### Saving and closing files

An asterisk next to a filename on its tab indicates that the file has changes that have not been saved.

Use **Ctrl+S** to save the current file or **Ctrl+Shift+S** to save it under a different name. To close a file, click the close button on its tab or press **Ctrl+W**. If the file has unsaved changes, WorkBench asks whether to save them.

Autosave is also available if you want the editor to periodically save files you are working on. It is disabled by default and can be turned on under Preferences.

### Opening files directly from Windows

WorkBench accepts a filename when Windows launches it. If you want to use it as your default editor for .usp or .usl files, right-click a file in Windows Explorer, select **Open with**, browse to `SPlusWorkbench.exe`, and select the option to always use that application for the file type.

Repeat this for each file type you want associated with WorkBench.

When WorkBench is launched with a filename, it opens that file instead of creating the document specified in your startup settings. Opening a file this way can start another instance of WorkBench.

## Editing SIMPL+ code

### Syntax highlighting

WorkBench recognizes SIMPL+ keywords, compiler directives, data types, strings, numbers, functions and comments. It also recognizes functions you define in your own code and identifiers used in event handlers, such as a digital input used in a PUSH event.

Nested braces, parentheses and square brackets are colored to help you see which opening and closing brackets belong together.

Everything inside a `#HELP_BEGIN` and `#HELP_END` block is treated like a comment. The editor does not try to interpret the module's help text as SIMPL+ code.

### Brackets and indentation

With automatic bracket closing enabled, typing an opening brace, parenthesis or square bracket inserts the matching closing bracket. If text is selected, typing an opening bracket can wrap the selection with the matching pair.

The editor can also display vertical indentation guides. These mark the indentation levels in the whitespace at the beginning of a line, making it easier to follow the scope of a function, event handler or nested statement.

The tab size, indentation guides and automatic bracket closing are all configurable in Preferences.

### Finding and replacing text

Press **Ctrl+F** to search the current document. Use **Ctrl+G** if you want to go directly to a particular line number.

For search and replace, press **F9** or select **Edit > Find and Replace...**. (FINALLY Parity with Simpl for Search and Replace)

1. If you only want to work on a particular section of your code, select that section before opening the Find and Replace window.
2. Enter the text you want to find and the text you want to replace it with.
3. Set **Match case** or **Whole word** if needed.
4. Use **Find Next**, **Replace Next** or **Replace All**.

If you did not select anything before opening the window, the operation applies to the whole document. If you selected a block of code, the operation stays inside that block. The window displays which scope it is using.

The scope is captured when the window opens. Selecting the next match does not change that scope. Close the window and select a different block if you want to change the area you are working on.

### Adding a symbol tree category

Place the cursor where you want the category directive inserted and click **Add Category** on the button bar, or select **Edit > Add Category...**.

Select a category from the Crestron symbol tree category list. You can filter the list by typing part of the category name. If you select category 46, Custom, enter the name you want to use.

For example, a custom category named Game will give you a directive like this:

```c
#CATEGORY "46" "Game"
```

Click **Insert** to add the directive to the source. As with other compiler directives, make sure the line is at the left margin and in the appropriate part of your module.

### Code Cleanup

**Tools > Code Cleanup** examines the current document and proposes changes to make the code more consistent.

There are two modes, selected in Preferences.

**Formatting only** cleans up unnecessary whitespace and corrects indentation based on the current tab size. It also moves compiler directives, recognized global declarations, input and output declarations, and the opening line of structure definitions to the left margin. Continuation lines in multiline declarations can remain indented.

There is a good reason for moving compiler directives all the way to the left. The SIMPL+ compiler can miss a directive that is indented.

**Formatting and light syntax correction** does the same formatting work but also looks for certain common missing semicolons, such as at the end of a complete input or output declaration, or after the closing brace of a structure.

For example:

```c
STRUCTURE Test
{
    STRING Name[20];
};
```

The semicolon after the closing brace is required for a structure. Most other closing braces in SIMPL+ do not need one.

Cleanup takes multiline declarations into account and does not add a semicolon to every line of a multiline input list. It also avoids interpreting comments, strings and module help text as code.

WorkBench shows a preview of the proposed changes, including the line number and the before and after text. Review the changes before accepting them. If you do not want them, cancel the operation. If you accept the changes and change your mind, **Ctrl+Z** undoes the cleanup as one operation.

Code Cleanup is not a full SIMPL+ parser or a replacement for the compiler. It is intentionally conservative about making syntax changes. Always compile your module after making changes to it.  This may be expanded in the future as time permits. no it's not a full refactoring tool.

## Compiling a module

### Selecting the control system targets

Use the **Target** drop-down on the button bar to select which control system series you are compiling for.

- 2-Series
- 3-Series
- 4-Series

You can select more than one target. If you are maintaining a module used for both 3-Series and 4-Series systems, for example, select both and compile once.

The default target is 4-Series. You can change the default selection in Preferences.

Each open module has its own compile target selection. If an existing module has a recognized target selection in its associated .ush header file, WorkBench uses that information. Otherwise it uses your defaults. Changing the target selection affects the next compile of that module.

### Build and Rebuild

Press **F12** or click **Build** to compile the active module.

Press **Ctrl+F12** or click **Rebuild** to request a rebuild. This is useful when a dependency has changed or when you want to force regeneration of the SIMPL# API files.

WorkBench saves the active module before starting the compiler. If it is a new file, you will be asked where to save it first. The module being compiled is read-only while the compiler is running.

SIMPL+ library source files (.usl) are not compiled directly from WorkBench. Save your library changes, then open and compile the .usp module that includes the library. Remember to save changes to any supporting files before you compile.  Simpl Windows is not informed of any compiles.  so it will not see your changes or it compiled. you have to manage Simpl yourself with a resync

### Reading the build results

The Build Output window displays the actual output from the Crestron compiler, along with a summary of the build.

- **Green:** A successful build with no errors or warnings.
- **Red:** Errors were detected. The number of errors is displayed.
- **Orange-yellow:** Warnings were detected. The number of warnings is displayed.

If there are errors and warnings, both counts are displayed. When compiling for multiple targets, the summary avoids counting identical compiler diagnostics twice just because they were reported for two different series. Review the target results in the output to see if a particular problem only applies to one series.

For example, a missing semicolon is still one source code error even if two targets report it. On the other hand, a function that is available on a 4-Series processor may not be available on an older series. Compiling successfully for one target does not mean the module compiled successfully for all the selected targets.

When the compiler identifies a source line with an error, its line number is highlighted in red and bold with a darker red background. Double-click an applicable diagnostic in Build Output to go to the source line. The error markers are cleared when you start the next compile.

Click **Build Output** to expand or collapse the panel. If the cursor is in the source editor, pressing **Esc** also collapses it. The **Clear** button clears the displayed compiler output.

By default, the panel opens when a compile starts. You can disable that behavior and leave the panel collapsed, with an animated progress indicator in the build bar showing that the compiler is running. There is also an option to collapse the panel automatically after a successful compile.

## Working with SIMPL# libraries

### What is an API file?

When you use a SIMPL# library in a SIMPL+ module, there are often functions, classes, properties, delegates and other members in that library that you need to know about while writing your SIMPL+ code.

Crestron's API file (.api) is a generated description of the interface available to SIMPL+. It is particularly useful if you have been given a compiled C# library and do not have the original C# source code.

The API file is a reference, not the library itself and not something you compile or edit to change the operation of the C# library.

### Generating the API file

For example, if you have a SIMPL# library called SSharpTicTacToe, the SIMPL+ module may contain this directive:

```c
#USER_SIMPLSHARP_LIBRARY "SSharpTicTacToe"
```

Place the compiled `SSharpTicTacToe.clz` library in the module's folder and make sure the compiler can resolve the library.

Save the module and press **F12** to compile it.

This is actually a two-step process. The first step is compiling the SIMPL+ module with the Crestron cross compiler. After a successful compile, WorkBench uses the installed Crestron header generation utility (`SPlusUtilities.dll`) to generate the API files for referenced SIMPL# libraries. This is done in a separate Windows PowerShell process.

WorkBench can use the .clz in the module's folder or a matching compiled DLL already present in the compiler's work folder. It also recognizes the `#CRESTRON_SIMPLSHARP_LIBRARY` directive, although it still needs access to a suitable local library file to generate its API.

The generated file is placed in the compiler's work folder next to the SIMPL+ module, normally named `SPlsWork`.

For the example above, you should have a file similar to:

```text
MyModule.usp
SSharpTicTacToe.clz
SPlsWork/
    SSharpTicTacToe.api
```

A normal Build can reuse an existing API file when it is already up to date. Use Rebuild to force API regeneration.

Note that WorkBench is not compiling the C# library from C# source. You still build the SIMPL# library using your usual SIMPL# development tools.

### Viewing the API file

Once an API file exists, either:

- Select **Tools > SIMPL# Library APIs** and select the library you want to view.
- Right-click inside the SIMPL+ source editor and select the library under **SIMPL# Library APIs**.

The list is based on the library directives in the current module and the matching API files found on disk.

The API viewer is read-only. You can copy text from the API file, use **Find** or **Ctrl+F** to search for a method or class name, and use **Reload** to reread the file after it has been regenerated.

There are two ways to display API files:

- In a separate window, which is useful if you want the API on another monitor.
- Docked to the right side of WorkBench, so you can refer to it while writing your SIMPL+ code.

To use the docked viewer, enable **Dock SIMPL# library APIs on right** under Preferences. Each open API has its own tab. Click the vertical **SIMPL# APIs** tab at the right edge of the window to expand or collapse the viewer. You can drag the divider to change the width.

### If an API file does not appear

First, make sure the SIMPL+ module compiled successfully. API generation is only attempted after a successful compile.

Look in Build Output for an **API warning**. You can have a successful SIMPL+ compile and still have a problem generating the API file.

Check the following:

- The name in the SIMPL# library directive matches the library name.
- The matching .clz is in the module's folder, or the compiled DLL is in the work folder.
- The compiler path in Preferences points to the actual Crestron installation, where `SPlusUtilities.dll` is located.
- Windows PowerShell is available.
- The generated .api file is in the work folder next to the module.

Try Rebuild if the library was changed or the existing API file is out of date. Reopen the API from the menu or use Reload in the viewer to read the new file.

## Using SIMPL+ Help

Place the cursor in a SIMPL+ keyword or function name and press **F1**. WorkBench attempts to open the matching topic in the installed Crestron SIMPL+ language reference.

If a specific topic cannot be found, it opens the general reference instead. You can also open the reference directly using **Help > SIMPL+ language reference**.

The help viewer runs separately from WorkBench and is designed not to block the editor. WorkBench attempts to reuse the existing help viewer rather than opening another help instance every time you press F1.

If help does not open, check the path to the .chm file under **Preferences > Settings > Crestron installation**.

## Preferences

Preferences are divided into two windows. **Settings** controls how WorkBench operates, and **Look and Feel** controls how it looks.

Your choices are saved when you click **Save** and retained the next time you run the application. Click **Cancel** if you do not want to apply the changes.

### Settings: Editor and build

Open **Preferences > Settings... > Editor and build**.

| Setting | What it does | Default |
| --- | --- | --- |
| Tab size (spaces) | Sets the width of an indentation level, from 1 to 8 spaces. Code Cleanup also uses this value. | 4 |
| Show indentation guides | Displays vertical guides in leading whitespace to make indentation levels easier to follow. | On |
| Code Cleanup | Selects formatting only or formatting and light syntax correction. | Formatting only |
| Automatically close brackets | Inserts matching closing brackets and allows wrapping selected code with bracket pairs. | On |
| Default compile targets | Selects one or more of the 2-Series, 3-Series and 4-Series targets for new modules and modules without a recognized .ush target selection. | 4-Series |
| Open build output when compiling | Expands Build Output at the beginning of a compile. Turn this off if you prefer to leave the panel collapsed and use the progress indicator. | On |
| Auto-collapse build output after a successful compile | Automatically collapses the expanded output panel when compilation and any required API generation succeed. A failed compile or failed API generation prevents automatic collapse. A successful build with compiler warnings can still collapse. | Off |
| Collapse after | Sets the delay before automatic collapse, from 0 to 60 seconds. A value of 0 collapses it immediately. | 3 seconds |
| Dock SIMPL# library APIs on right | Displays API files in the collapsible right-hand panel rather than separate windows. | Off |
| Automatically save modified files | Periodically saves modified, previously named modules and libraries. Untitled files still need to be saved manually. | Off |
| Save every | Sets the autosave interval to 1, 2, 5, 10, 15 or 30 minutes. | 5 minutes |

Autosave writes to your actual source files, not a separate recovery copy. WorkBench avoids automatically overwriting a file it detects has been changed on disk by another application. Autosave is not a substitute for keeping your code in source control or maintaining backups.

### Settings: Startup and templates

Open **Preferences > Settings... > Startup and templates**.

| Setting | What it does | Default |
| --- | --- | --- |
| Template folder | The folder containing the .tpl files listed under File > New > From a template. Browse to another folder or use the default folder button. | Documents\Crestron\S+Templates |
| When WorkBench starts | Determines whether to open no document, a blank module or a new module from a template. | Blank module |
| Startup template | Selects which .tpl file to use when starting with a template. Click Refresh after adding or removing templates. | None selected |

If the selected startup template is not available, WorkBench starts with a blank module instead. If a file was passed to WorkBench by Windows, that file is opened rather than creating a startup document.

### Creating your own templates

A template is simply a text file containing SIMPL+ source code that you want to start with when you create a new module.

The default template folder is in your Windows Documents folder:

```text
Documents\Crestron\S+Templates
```

Create the folder if it does not exist.

If you like the default new module provided by the Crestron SIMPL+ editor, open that editor and create a new module, leaving its default code in place. Save that source as `default.tpl` in the template folder. If the Crestron editor adds a .usp extension, rename the saved file in Windows Explorer so its actual extension is .tpl.

You can create additional templates for things you regularly write, such as a standard device control module or a module that uses a TCP socket. Include whatever compiler directives, input and output declarations, function headers and comments you normally start with.

WorkBench lists the .tpl files directly in the configured folder under **File > New > From a template...**. Creating a module from a template makes a new, unsaved source document. Saving that new document does not overwrite the template.

To start with your default template every time WorkBench opens, set **When WorkBench starts** to **New module from template**, and select `default.tpl` as the startup template.

### Settings: Crestron installation

Open **Preferences > Settings... > Crestron installation**.

| Setting | What it does |
| --- | --- |
| SIMPL+ cross compiler | Path to `SPlusCC.exe` in the installed Crestron tools. WorkBench calls this executable to build SIMPL+ modules. |
| SIMPL+ language reference (.chm) | Path to the installed compiled HTML help file. WorkBench uses this for F1 context help and the full language reference. |

WorkBench attempts to locate these files when the paths have not been configured. If you have multiple Crestron installations or installed the tools in a nonstandard folder, use the Browse buttons to select the appropriate files.

Do not move just the compiler executable into the WorkBench folder. It relies on other files from the Crestron installation, and should remain where Crestron installed it.

## Look and Feel

Open **Preferences > Look and Feel...**.

| Setting | What it does | Default |
| --- | --- | --- |
| Appearance | Selects the built-in Light or Dark appearance. | Light |
| Editor font | Selects the font used to display source code. A fixed-width font works best for code. | Consolas |
| Size (pt) | Sets the editor font size, from 7 to 48 points. | 11 |
| Import theme... | Loads supported colors from a Visual Studio .vssettings or .vstheme file. | None |
| Use default colors | Removes the imported theme and returns to the built-in colors for the selected Light or Dark appearance. | |
| Apply theme to | Chooses whether imported theme colors affect only the code editor or the whole WorkBench interface. | Editor only |

The preview in the window gives you an idea of what the selected font and colors will look like before you save them.

### Importing a Visual Studio theme

1. Open **Preferences > Look and Feel...**.
2. Click **Import theme...** and select a .vssettings or .vstheme file.
3. Select the scope under **Apply theme to**.
4. Review the preview and click **Save**.

If you choose **Editor only**, the imported colors are used for the code editor while the rest of the application retains the selected Light or Dark appearance.

If you choose **Whole WorkBench**, the application also uses colors from the imported theme for its menus, toolbar, tabs, panels, controls and application dialogs. When a theme does not specify a particular interface color, WorkBench derives suitable colors or uses its built-in defaults.

Not every Visual Studio theme specifies the same set of colors, and Windows-controlled title bars and native dialogs may retain their system appearance. WorkBench imports supported color settings rather than attempting to reproduce the entire Visual Studio interface.

## Keyboard shortcuts

| Shortcut | Operation |
| --- | --- |
| Ctrl+N | Create a blank module |
| Ctrl+O | Open one or more source files |
| Ctrl+S | Save the current document |
| Ctrl+Shift+S | Save the current document under another name |
| Ctrl+W | Close the current source tab |
| Ctrl+F | Find text |
| F9 | Find and Replace |
| Ctrl+G | Go to a line number |
| Ctrl+Z | Undo |
| Ctrl+Y | Redo |
| Ctrl+X | Cut |
| Ctrl+C | Copy |
| Ctrl+V | Paste |
| Ctrl+A | Select all |
| F1 | Show context-sensitive SIMPL+ help |
| F12 | Build the current module |
| Ctrl+F12 | Rebuild the current module |
| Esc | Collapse Build Output when focus is in the source editor |

When the docked API viewer has focus, **Ctrl+F** searches the API file and **Ctrl+W** closes the selected API tab rather than the source file.

## A few things to know

WorkBench stores your preferences independently of where you keep the executable. The settings and recent-file history are stored in your Windows user profile under:

```text
%LOCALAPPDATA%\SPlusWorkbench
```

You can use the original Crestron editor alongside WorkBench. Just be careful about editing the same source file in two applications at the same time, particularly if you have autosave enabled.

WorkBench does not replace the need to compile and test your code on the control system series it was written for. It is a different editor for the same language and compiler.

The source code, releases and project updates are available through [Tim's GitHub](https://github.com/CTI-Tim).
