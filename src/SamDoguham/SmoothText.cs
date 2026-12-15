using System.Drawing.Text;
using System.Windows.Forms;

namespace SamDoguham
{
    // 윈도우 기본 방식(클리어타입)은 글자를 가로로만 부드럽게 그려서, 내장 글꼴의 가로획이 계단처럼 깨져 보인다.
    // 글자를 보여 주는 칸은 모두 아래 두 가지를 써서 가로·세로 모두 부드럽게 그린다.

    /// <summary>글자가 깨지지 않는 Label. 새 글자 칸을 만들 때 Label 대신 쓴다.</summary>
    public class SmoothLabel : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.TextRenderingHint = Theme.TextHint;
            base.OnPaint(e);
        }
    }

    /// <summary>글자가 깨지지 않는 Button. Theme.FlatButton이 이것을 만든다.</summary>
    public class SmoothButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.TextRenderingHint = Theme.TextHint;
            base.OnPaint(e);
        }
    }
}
