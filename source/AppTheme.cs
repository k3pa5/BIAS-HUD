using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace BiasHudStudio {
    static class AppTheme {
        static readonly Color Bg=Color.FromArgb(15,20,27),Card=Color.FromArgb(24,33,43),Field=Color.FromArgb(37,49,62),Ink=Color.FromArgb(237,242,248);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
        public static Form Dialog(Form form){
            form.BackColor=Bg;form.ForeColor=Ink;form.Font=new Font("Segoe UI",10);form.HandleCreated+=(s,e)=>{try{int one=1;if(DwmSetWindowAttribute(form.Handle,20,ref one,4)!=0)DwmSetWindowAttribute(form.Handle,19,ref one,4);}catch{}};
            form.Shown+=(s,e)=>{StyleChildren(form);};return form;
        }
        public static void Combo(ComboBox c){
            c.FlatStyle=FlatStyle.Flat;c.ForeColor=Ink;c.BackColor=Field;if(c.DrawMode!=DrawMode.Normal)return;c.DrawMode=DrawMode.OwnerDrawFixed;c.DrawItem+=(s,e)=>{using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(34,66,71):Field))e.Graphics.FillRectangle(b,e.Bounds);if(e.Index>=0&&e.Index<c.Items.Count)TextRenderer.DrawText(e.Graphics,c.Items[e.Index].ToString(),c.Font,e.Bounds,Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);};
        }
        static void StyleChildren(Control root){
            foreach(Control c in root.Controls){
                var button=c as Button;if(button!=null&&button.BackColor==SystemColors.Control){button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;button.BackColor=Field;button.ForeColor=Ink;button.MinimumSize=new Size(0,32);}
                var text=c as TextBox;if(text!=null){text.BackColor=Card;text.ForeColor=Ink;text.BorderStyle=BorderStyle.FixedSingle;}
                var combo=c as ComboBox;if(combo!=null)Combo(combo);
                var number=c as NumericUpDown;if(number!=null){number.BackColor=Field;number.ForeColor=Ink;}
                StyleChildren(c);
            }
        }
    }
}
