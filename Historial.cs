using System;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace Diegod
{
    public partial class Historial : Form
    {
        public Historial()
        {
            InitializeComponent();
            Ayudas.Configurar(this);
            Load += Historial_Load;

            bttnImprimirReporte.FlatStyle = FlatStyle.Flat;
            bttnImprimirReporte.BackColor = Color.Orange;
            bttnImprimirReporte.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            bttnImprimirReporte.Cursor = Cursors.Hand;

            // Configuro dtp para meses
            dtpFechaPagos.Format = DateTimePickerFormat.Custom;
            dtpFechaPagos.CustomFormat = "MMMM yyyy";
            dtpFechaPagos.ShowUpDown = true;
            dtpFechaPagos.ValueChanged += (s, e) => ActualizarTotalesPorMes();

            // Acomodo todo dentro de la barra amarilla (antes el boton y el selector se salian por abajo)
            dtpFechaPagos.Top = 13;
            bttnImprimirReporte.Top = 8;
            bttnImprimirReporte.Height = 34;
            foreach (var l in new Label[] { label1, label2, label3, lblCobrado, lblPagado, lblTotal })
                l.Top = 14;
            DGViewHistorial.Top = 62;
            DGViewHistorial.Height = ClientSize.Height - 62 - 12;
            DGViewHistorial.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            // La ultima columna ocupa el ancho que sobra, para que la tabla llene la pantalla
            Shown += (s, e) =>
            {
                if (DGViewHistorial.Columns.Count > 0)
                    DGViewHistorial.Columns[DGViewHistorial.Columns.Count - 1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            };
        }
        private void Historial_Load(object sender, EventArgs e)
        {
            CargarHistorial();

            // Suscribirse a los eventos de la grilla
            DGViewHistorial.CurrentCellDirtyStateChanged += DGViewHistorial_CurrentCellDirtyStateChanged;
            DGViewHistorial.CellValueChanged += DGViewHistorial_CellValueChanged;
            DGViewHistorial.RowPrePaint += DGViewHistorial_RowPrePaint;
        }

        private void DGViewHistorial_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (DGViewHistorial.IsCurrentCellDirty)
                DGViewHistorial.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }
        private void ActualizarTotalesPorMes()
        {
            int m = dtpFechaPagos.Value.Month;
            int y = dtpFechaPagos.Value.Year;

            var dt = HistorialFunciones.RegistroHistorial();
            decimal sumCobrado = 0m, sumPagado = 0m;

            foreach (DataRow row in dt.Rows)
            {
                if (row["Anulado"] is bool anulado && anulado)
                    continue; // los pagos anulados no suman
                var fp = row.Field<DateTime>("FechaPago");
                if (fp.Month != m || fp.Year != y)
                    continue;

                decimal? montoLeido = PagosPendientes.ParseMonto(row["Monto"].ToString());
                if (!montoLeido.HasValue)
                    continue;
                decimal monto = montoLeido.Value;

                var trans = row["Transaccion"].ToString();
                if (trans == "Cobrar")
                    sumCobrado += monto;
                else
                    sumPagado += monto;
            }

            lblCobrado.Text = PagosPendientes.Dinero(sumCobrado);
            lblPagado.Text = PagosPendientes.Dinero(sumPagado);

            // TODO: Asegúrate de que lblTotal exista en el diseñador
            decimal total = sumCobrado - sumPagado;
            lblTotal.Text = PagosPendientes.Dinero(total);
        }
        private void CargarHistorial()
        {
            HistorialFunciones.BindToGrid(DGViewHistorial);
            DGViewHistorial.ClearSelection();
            ActualizarTotalesPorMes();
        }

        private void DGViewHistorial_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            // Solo si cambiaron en la columna “Anulado”
            if (e.ColumnIndex < 0 || DGViewHistorial.Columns[e.ColumnIndex].Name != "Anulado")
                return;

            var row = DGViewHistorial.Rows[e.RowIndex];
            int id = Convert.ToInt32(row.Cells["ID"].Value);
            bool anulado = Convert.ToBoolean(row.Cells["Anulado"].Value);

            // Actualizar en la BD
            HistorialFunciones.ModificarAnuladoHistorial(id, anulado);

            // Repintar fila y recalcular los totales del mes
            DGViewHistorial.InvalidateRow(e.RowIndex);
            ActualizarTotalesPorMes();
        }

        private void DGViewHistorial_RowPrePaint(object sender, DataGridViewRowPrePaintEventArgs e)
        {
            var row = DGViewHistorial.Rows[e.RowIndex];
            if (row.Cells["Anulado"].Value is bool an && an)
                row.DefaultCellStyle.BackColor = Tema.FilaInactiva;
            else
                row.DefaultCellStyle.BackColor = Tema.FilaNormal;
        }
        private void BttnLimpiar_Click(object sender, EventArgs e)
        {
            CargarHistorial();
            LimpiarCampos();
        }

        private void BttnX_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void BttnRetroceder_Click(object sender, EventArgs e)
        {
            Ayudas.Volver(this);
        }

        private void LimpiarCampos()
        {
            // tu lógica para limpiar inputs si hace falta
        }
        private void bttnImprimirReporte_Click(object sender, EventArgs e)
        {
            HistorialFunciones.ImprimirHistorialMes(dtpFechaPagos.Value);
        }
    }
}
