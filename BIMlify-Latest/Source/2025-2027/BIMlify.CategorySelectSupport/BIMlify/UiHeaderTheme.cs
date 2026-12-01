using System.Drawing;
using System.Windows.Forms;
namespace BIMlify {public static class UiHeaderTheme {
 public static void SetInk(DataGridViewCellStyle style,Color ink){style.ForeColor=ink;style.SelectionForeColor=ink;style.SelectionBackColor=style.BackColor.IsEmpty?Color.FromArgb(247,247,245):style.BackColor;}
}}
