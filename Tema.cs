using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Diegod
{
    /// <summary>
    /// Colores de la aplicación (modo claro con amarillo suave y modo oscuro), barra superior amarilla
    /// con los botones de configuración y minimizar. Se aplica en tiempo de ejecución a todas las pantallas
    /// y se puede cambiar en cualquier momento sin reiniciar.
    /// </summary>
    internal static class Tema
    {
        public enum Fila { Normal, Inactiva, Ok, Alerta, Pendiente }

        public static bool Oscuro { get; private set; }

        private static readonly string Archivo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Diegod", "config.ini");

        private static readonly ToolTip Ayuda = new ToolTip();

        private sealed class Original
        {
            public Color Back, Fore, Hover, Borde;
            public int GrosorBorde;
            public FlatStyle EstiloCombo;
            public bool Redondeado;
            public bool Headers;
            public Color Grid, GridFondo, CeldaBack, CeldaFore, SelBack, SelFore;
            public Color CabBack, CabFore, CabSelBack, CabSelFore;
        }

        private static readonly ConditionalWeakTable<Control, Original> Originales = new ConditionalWeakTable<Control, Original>();

        static Tema()
        {
            try
            {
                if (File.Exists(Archivo)) Oscuro = File.ReadAllText(Archivo).Contains("tema=oscuro");
            }
            catch { /* sin configuracion guardada: modo claro */ }
        }

        // ---------- Paleta ----------
        private static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

        public static Color Fondo => Oscuro ? C(0x1F1F1F) : C(0xFFF9C4);
        public static Color Barra => Oscuro ? C(0x2A2A2A) : Color.Gold;
        public static Color LineaBarra => Oscuro ? Color.Gold : C(0xC9A300);
        public static Color Tarjeta => Oscuro ? C(0x2B2B2B) : C(0xFFF3A3);
        public static Color Texto => Oscuro ? C(0xEDEDED) : Color.Black;
        public static Color Campo => Oscuro ? C(0x383838) : Color.White;
        public static Color FondoTabla => Oscuro ? C(0x1F1F1F) : C(0xFFFDE7);
        public static Color Seleccion => Oscuro ? C(0x5C4B00) : C(0xFFD54F);

        public static Color FilaNormal => ColorFila(Fila.Normal, Oscuro);
        public static Color FilaInactiva => ColorFila(Fila.Inactiva, Oscuro);
        public static Color FilaOk => ColorFila(Fila.Ok, Oscuro);
        public static Color FilaAlerta => ColorFila(Fila.Alerta, Oscuro);
        public static Color FilaPendiente => ColorFila(Fila.Pendiente, Oscuro);

        private static Color ColorFila(Fila tipo, bool oscuro)
        {
            switch (tipo)
            {
                case Fila.Inactiva: return oscuro ? C(0x1A1A1A) : C(0xE0E0E0);
                case Fila.Ok: return oscuro ? C(0x24462B) : C(0xC8E6C9);
                case Fila.Alerta: return oscuro ? C(0x5E2626) : C(0xEF9A9A);
                case Fila.Pendiente: return oscuro ? C(0x4D4118) : C(0xFFE082);
                default: return oscuro ? C(0x2F2F2F) : C(0xFFF59D);
            }
        }

        private static Color Mezclar(Color a, Color b, double t)
        {
            return Color.FromArgb(255,
                (int)(a.R * (1 - t) + b.R * t),
                (int)(a.G * (1 - t) + b.G * t),
                (int)(a.B * (1 - t) + b.B * t));
        }

        private static Color Contraste(Color fondo)
        {
            double luz = 0.299 * fondo.R + 0.587 * fondo.G + 0.114 * fondo.B;
            return luz > 140 ? Color.Black : C(0xEDEDED);
        }

        private static bool EsTextoComun(Color c)
        {
            return c.ToArgb() == Color.Black.ToArgb() || c.ToArgb() == Color.White.ToArgb()
                || c.ToArgb() == SystemColors.ControlText.ToArgb() || c.ToArgb() == SystemColors.WindowText.ToArgb();
        }

        // ---------- Cambio de modo ----------
        public static void Cambiar(bool oscuro)
        {
            if (oscuro == Oscuro) return;
            bool viejo = Oscuro;
            Oscuro = oscuro;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
                File.WriteAllText(Archivo, oscuro ? "tema=oscuro" : "tema=claro");
            }
            catch { /* si no se puede guardar, el cambio vale igual para esta sesion */ }

            foreach (Form f in Application.OpenForms.Cast<Form>().ToList())
            {
                RemapearFilas(f, viejo);
                Aplicar(f);
            }
        }

        private static void RemapearFilas(Control raiz, bool viejo)
        {
            foreach (Control c in raiz.Controls)
            {
                if (c is DataGridView g)
                {
                    foreach (DataGridViewRow row in g.Rows)
                    {
                        int actual = row.DefaultCellStyle.BackColor.ToArgb();
                        foreach (Fila tipo in Enum.GetValues(typeof(Fila)))
                        {
                            if (actual == ColorFila(tipo, viejo).ToArgb())
                            {
                                row.DefaultCellStyle.BackColor = ColorFila(tipo, Oscuro);
                                break;
                            }
                        }
                    }
                }
                if (c.HasChildren) RemapearFilas(c, viejo);
            }
        }

        // ---------- Aplicar a una pantalla ----------
        public static void Aplicar(Form f)
        {
            f.SuspendLayout();
            f.BackColor = Fondo;
            DobleBuffer(f);
            InstalarBarra(f);
            Recorrer(f);
            f.ResumeLayout(true);
            f.Invalidate(true);
        }

        private static void Recorrer(Control padre)
        {
            foreach (Control c in padre.Controls)
            {
                if (c.Name != "pnlBarraTitulo" && c.Name != "pnlBarraLinea" && !(c is Button b && b.Name.StartsWith("BttnTema"))) Estilizar(c);
                if (c.HasChildren) Recorrer(c);
            }
        }

        private static readonly System.Reflection.PropertyInfo PropDobleBuffer =
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>Evita el parpadeo al abrir y redibujar pantallas con muchos controles.</summary>
        private static void DobleBuffer(Control c)
        {
            try { PropDobleBuffer?.SetValue(c, true); } catch { /* solo mejora visual */ }
        }

        private static Original Capturar(Control c)
        {
            if (Originales.TryGetValue(c, out var o)) return o;
            o = new Original { Back = c.BackColor, Fore = c.ForeColor };
            if (c is Button b) { o.Hover = b.FlatAppearance.MouseOverBackColor; o.Borde = b.FlatAppearance.BorderColor; o.GrosorBorde = b.FlatAppearance.BorderSize; }
            if (c is ComboBox cmb) o.EstiloCombo = cmb.FlatStyle;
            if (c is DataGridView g)
            {
                o.Headers = g.EnableHeadersVisualStyles;
                o.Grid = g.GridColor;
                o.GridFondo = g.BackgroundColor;
                o.CeldaBack = g.DefaultCellStyle.BackColor;
                o.CeldaFore = g.DefaultCellStyle.ForeColor;
                o.SelBack = g.DefaultCellStyle.SelectionBackColor;
                o.SelFore = g.DefaultCellStyle.SelectionForeColor;
                o.CabBack = g.ColumnHeadersDefaultCellStyle.BackColor;
                o.CabFore = g.ColumnHeadersDefaultCellStyle.ForeColor;
                o.CabSelBack = g.ColumnHeadersDefaultCellStyle.SelectionBackColor;
                o.CabSelFore = g.ColumnHeadersDefaultCellStyle.SelectionForeColor;
            }
            if (c is DataGridView || c is Panel) DobleBuffer(c);
            Originales.Add(c, o);
            return o;
        }

        private static Color FondoEfectivo(Control c)
        {
            for (Control p = c.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return Fondo;
        }

        private static void Estilizar(Control c)
        {
            var o = Capturar(c);

            if (c is Panel p)
            {
                p.BackColor = ColorPanel(o.Back);
            }
            else if (c is Label || c is CheckBox || c is RadioButton)
            {
                // Etiquetas y casillas: el color del texto se elige segun el fondo que tienen detras
                // (las que no tienen color propio heredan el del contenedor, por eso no se mira si son transparentes)
                bool esTitulo = o.Back.ToArgb() == Color.Gold.ToArgb();
                if (!esTitulo && EsTextoComun(o.Fore))
                    c.ForeColor = Contraste(FondoEfectivo(c));
                else if (esTitulo)
                {
                    // Titulos de cada tarjeta: etiqueta dorada en claro, texto dorado sobre fondo oscuro en oscuro
                    c.BackColor = Oscuro ? Color.Transparent : o.Back;
                    c.ForeColor = Oscuro ? Color.Gold : o.Fore;
                }
            }
            else if (c is TextBox t)
            {
                if (Oscuro)
                {
                    t.BackColor = Campo;
                    if (EsTextoComun(o.Fore) && t.ForeColor.ToArgb() != Color.Gray.ToArgb()) t.ForeColor = Texto;
                }
                else
                {
                    t.BackColor = o.Back;
                    if (t.ForeColor.ToArgb() != Color.Gray.ToArgb()) t.ForeColor = o.Fore;
                }
            }
            else if (c is ComboBox cb)
            {
                cb.BackColor = Oscuro ? Campo : o.Back;
                cb.ForeColor = Oscuro ? Texto : o.Fore;
                cb.FlatStyle = Oscuro ? FlatStyle.Flat : o.EstiloCombo;
            }
            else if (c is DateTimePicker d)
            {
                d.CalendarMonthBackground = Oscuro ? Campo : Color.White;
                d.CalendarForeColor = Oscuro ? Texto : Color.Black;
                d.CalendarTitleBackColor = Oscuro ? C(0x1A1A1A) : SystemColors.ActiveCaption;
                d.CalendarTitleForeColor = Oscuro ? Color.Gold : SystemColors.ActiveCaptionText;
            }
            else if (c is DataGridView g)
            {
                EstilizarTabla(g, o);
            }
            else if (c is Button b)
            {
                EstilizarBoton(b, o);
            }
        }

        private static bool EsNaranja(Color c)
        {
            return c.ToArgb() == Color.Orange.ToArgb() || c.ToArgb() == Color.DarkOrange.ToArgb()
                || (c.R >= 200 && c.G >= 100 && c.G <= 180 && c.B <= 80);
        }

        private static bool EsMarronOscuro(Color c) => c.R < 110 && c.G < 70 && c.B < 40 && c.R > c.B;

        private static void EstilizarBoton(Button b, Original o)
        {
            if (!o.Redondeado && !(b.FindForm() is Menu && b.Width > 120))
            {
                o.Redondeado = true;
                Redondear(b, 6);
            }

            if (b.FindForm() is Menu && o.Back.ToArgb() == Color.LightYellow.ToArgb())
            {
                b.BackColor = Oscuro ? C(0x333333) : Color.White;
                b.ForeColor = Oscuro ? Texto : o.Fore;
                b.FlatAppearance.MouseOverBackColor = Oscuro ? C(0x4D4D4D) : o.Hover;
                return;
            }

            if (EsMarronOscuro(o.Back))
            {
                // Boton principal (OK): dorado con texto negro en oscuro
                b.BackColor = Oscuro ? Color.Gold : o.Back;
                b.ForeColor = Oscuro ? Color.Black : o.Fore;
                b.FlatAppearance.MouseOverBackColor = Oscuro ? C(0xFFD966) : o.Hover;
                b.FlatAppearance.BorderColor = o.Borde;
                b.FlatAppearance.BorderSize = o.GrosorBorde;
            }
            else if (EsNaranja(o.Back))
            {
                // Botones secundarios (Buscar, Limpiar, volver): gris con borde dorado en oscuro
                b.BackColor = Oscuro ? C(0x383838) : o.Back;
                b.ForeColor = Oscuro ? Color.Gold : o.Fore;
                b.FlatAppearance.MouseOverBackColor = Oscuro ? C(0x4A4A4A) : o.Hover;
                b.FlatAppearance.BorderColor = Oscuro ? Color.Gold : o.Borde;
                b.FlatAppearance.BorderSize = Oscuro ? 1 : o.GrosorBorde;
            }
        }

        /// <summary>Esquinas redondeadas.</summary>
        private static void Redondear(Control c, int radio)
        {
            void Ajustar()
            {
                if (c.Width <= 0 || c.Height <= 0) return;
                int d = radio * 2;
                using (var gp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    gp.AddArc(0, 0, d, d, 180, 90);
                    gp.AddArc(c.Width - d, 0, d, d, 270, 90);
                    gp.AddArc(c.Width - d, c.Height - d, d, d, 0, 90);
                    gp.AddArc(0, c.Height - d, d, d, 90, 90);
                    gp.CloseFigure();
                    c.Region = new Region(gp);
                }
            }
            Ajustar();
            c.SizeChanged += (s, e) => Ajustar();
        }

        private static Color ColorPanel(Color orig)
        {
            int a = orig.ToArgb();
            if (a == Color.Black.ToArgb()) return orig; // lineas decorativas
            if (a == Color.LightYellow.ToArgb()) return Oscuro ? C(0x3A3A3A) : orig;
            if (a == Color.DarkGoldenrod.ToArgb() || a == Color.Goldenrod.ToArgb() || a == Color.Gold.ToArgb()) return Tarjeta;
            return Oscuro ? Mezclar(orig, C(0x1F1F1F), 0.6) : Mezclar(orig, Color.White, 0.65);
        }

        private static void EstilizarTabla(DataGridView g, Original o)
        {
            if (Oscuro)
            {
                g.BackgroundColor = FondoTabla;
                g.GridColor = C(0x3E3E3E);
                g.EnableHeadersVisualStyles = false;
                g.ColumnHeadersDefaultCellStyle.BackColor = C(0x141414);
                g.ColumnHeadersDefaultCellStyle.ForeColor = Color.Gold;
                g.ColumnHeadersDefaultCellStyle.SelectionBackColor = C(0x141414);
                g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.Gold;
                g.DefaultCellStyle.BackColor = FilaNormal;
                g.DefaultCellStyle.ForeColor = Texto;
                g.DefaultCellStyle.SelectionBackColor = Seleccion;
                g.DefaultCellStyle.SelectionForeColor = Color.White;
            }
            else
            {
                g.BackgroundColor = FondoTabla;
                g.GridColor = o.Grid;
                g.EnableHeadersVisualStyles = o.Headers;
                g.ColumnHeadersDefaultCellStyle.BackColor = o.CabBack;
                g.ColumnHeadersDefaultCellStyle.ForeColor = o.CabFore;
                g.ColumnHeadersDefaultCellStyle.SelectionBackColor = o.CabSelBack;
                g.ColumnHeadersDefaultCellStyle.SelectionForeColor = o.CabSelFore;
                g.DefaultCellStyle.BackColor = FilaNormal;
                g.DefaultCellStyle.ForeColor = o.CeldaFore;
                g.DefaultCellStyle.SelectionBackColor = Seleccion;
                g.DefaultCellStyle.SelectionForeColor = Color.Black;
            }
        }

        // ---------- Barra superior con configuracion y minimizar ----------
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);

        private static void InstalarBarra(Form f)
        {
            Panel barra = f.Controls["pnlBarraTitulo"] as Panel;
            if (barra == null)
            {
                if (!(f.Controls["BttnX"] is Button x)) return;
                int alto = x.Top * 2 + x.Height;
                barra = new Panel
                {
                    Name = "pnlBarraTitulo",
                    Location = new Point(0, 0),
                    Size = new Size(f.ClientSize.Width, alto),
                    TabStop = false
                };
                barra.MouseDown += (s, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    ReleaseCapture();
                    SendMessage(f.Handle, 0xA1, 0x2, 0);
                };
                f.Controls.Add(barra);
                var linea = new Panel { Name = "pnlBarraLinea", Location = new Point(0, alto - 3), Size = new Size(f.ClientSize.Width, 3), TabStop = false };
                f.Controls.Add(linea);
                linea.SendToBack();
                barra.SendToBack();

                // Los dos botones nuevos van justo a la izquierda de Limpiar (o del boton de volver)
                Rectangle rCfg, rMin;
                if (f is Menu)
                {
                    rCfg = new Rectangle(818, x.Top, 40, x.Height);
                    rMin = new Rectangle(862, x.Top, 40, x.Height);
                }
                else
                {
                    Control ancla = f.Controls["bttnLimpiar"] ?? f.Controls["BttnRetroceder"] ?? x;
                    rCfg = new Rectangle(ancla.Left - 76, x.Top, 32, x.Height);
                    rMin = new Rectangle(ancla.Left - 38, x.Top, 32, x.Height);
                }

                var cfg = NuevoBoton("BttnTemaConfig", "⚙", "Configuración", rCfg, 12F);
                var min = NuevoBoton("BttnTemaMinimizar", "—", "Minimizar", rMin, 11F);
                min.Click += (s, e) => f.WindowState = FormWindowState.Minimized;

                var menu = new ContextMenuStrip();
                var itemOscuro = new ToolStripMenuItem("Modo oscuro");
                itemOscuro.Click += (s, e) => Cambiar(!Oscuro);
                menu.Items.Add(itemOscuro);
                menu.Opening += (s, e) => itemOscuro.Checked = Oscuro;
                cfg.Click += (s, e) => menu.Show(cfg, new Point(0, cfg.Height));

                f.Controls.Add(cfg);
                f.Controls.Add(min);
                cfg.BringToFront();
                min.BringToFront();
            }

            barra.BackColor = Barra;
            // Las etiquetas y casillas que quedan sobre la barra pasan a ser de la barra: asi toman su color
            // (si no, se dibujaban con un recuadro del color del fondo claro)
            foreach (Control c in f.Controls.Cast<Control>().ToList())
            {
                if ((c is Label || c is CheckBox) && c.Top < barra.Height && c.Bottom <= barra.Height + 6)
                    barra.Controls.Add(c);
            }
            // la barra y su linea siempre quedan al fondo, detras de lo que cada pantalla agregue
            if (f.Controls["pnlBarraLinea"] is Panel linea0) linea0.SendToBack();
            barra.SendToBack();
            if (f.Controls["pnlBarraLinea"] is Panel ln) ln.BackColor = LineaBarra;
            foreach (string nombre in new[] { "BttnTemaConfig", "BttnTemaMinimizar" })
            {
                if (f.Controls[nombre] is Button b)
                {
                    b.BackColor = Oscuro ? C(0x383838) : Color.LightYellow;
                    b.ForeColor = Oscuro ? Color.Gold : Color.Black;
                    b.FlatAppearance.MouseOverBackColor = Oscuro ? C(0x4A4A4A) : Color.White;
                    b.FlatAppearance.BorderColor = Oscuro ? Color.Gold : Color.Black;
                }
            }
        }

        private static Button NuevoBoton(string nombre, string texto, string ayuda, Rectangle r, float tamano)
        {
            var b = new Button
            {
                Name = nombre,
                Text = texto,
                Bounds = r,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Symbol", tamano, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.Black;
            Ayuda.SetToolTip(b, ayuda);
            return b;
        }
    }
}
