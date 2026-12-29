using System.Windows.Controls;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Search;

namespace SPlusWorkbench;

// State owned by a single source tab, not shared across documents.
public partial class MainWindow
{
    private sealed class DocumentTab
    {
        public SourceFile File { get; }
        public TextEditor Editor { get; }
        public ErrorLineNumberMargin ErrorMargin { get; }
        public BracketEditing Brackets { get; }
        public IndentationGuideRenderer IndentationGuides { get; }
        public TabItem Tab { get; }
        public TextBlock Caption { get; }
        public string UntitledName { get; }
        private SearchPanel? search;
        public string SavedText { get; set; }
        public bool Dirty { get; set; }
        public CompileTargets Targets { get; set; }

        public DocumentTab(SourceFile file, TextEditor editor, TabItem tab, TextBlock caption, string name,
            ErrorLineNumberMargin errorMargin, BracketEditing brackets, IndentationGuideRenderer indentationGuides)
        {
            File = file;
            Editor = editor;
            ErrorMargin = errorMargin;
            Brackets = brackets;
            IndentationGuides = indentationGuides;
            Tab = tab;
            Caption = caption;
            UntitledName = name;
            SavedText = editor.Text;
        }

        public void OpenFind()
        {
            // Attach search only on demand after the editor is loaded.
            search ??= SearchPanel.Install(Editor.TextArea);
            search.Open();
            search.Reactivate();
        }
    }
}
