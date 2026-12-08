using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace ShopEase
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LoginForm());
        }
    }

    // ---------- Utilities ----------
    public static class PasswordHasher
    {
        public static string Hash(string password)
        {
            using (SHA256 sha = SHA256.Create())
            {
                StringBuilder sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(password)))
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    public static class Session
    {
        public static User CurrentUser { get; set; }
        public static void Logout() { CurrentUser = null; }
    }

    // Helper that creates controls, so no Designer work is needed
    static class UI
    {
        public static T Add<T>(Control parent, string text, int x, int y, int width) where T : Control, new()
        {
            T c = new T { Text = text, Location = new Point(x, y), Width = width };
            parent.Controls.Add(c);
            return c;
        }

        public static readonly Color Navy = Color.FromArgb(31, 57, 100);

        public static Label Text(Control p, string text, int x, int y, float size, Color color, bool bold)
        {
            Label l = new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = color,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular)
            };
            p.Controls.Add(l);
            return l;
        }

        public static Panel Header(Form f, string title, string subtitle)
        {
            Panel p = new Panel { Dock = DockStyle.Top, Height = 80, BackColor = Navy };
            f.Controls.Add(p);
            Text(p, title, 20, 10, 18, Color.White, true);
            Text(p, subtitle, 22, 50, 10, Color.White, false);
            return p;
        }

        public static Button Button(Control p, string text, int x, int y, int width, bool primary)
        {
            Button b = Add<Button>(p, text, x, y, width);
            b.Height = 36;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = primary ? Navy : Color.Gainsboro;
            b.ForeColor = primary ? Color.White : Color.Black;
            return b;
        }

        public static void Setup(Form f, string title, int width, int height)
        {
            f.Text = title;
            f.Font = new Font("Segoe UI", 10);
            f.BackColor = Color.FromArgb(240, 240, 240);
            f.FormBorderStyle = FormBorderStyle.FixedSingle;
            f.MaximizeBox = false;
            f.ClientSize = new Size(width, height);
            f.StartPosition = FormStartPosition.CenterScreen;
        }
    }

    // ---------- Models (inheritance + polymorphism) ----------
    public abstract class User
    {
        public int UserId { get; private set; }
        public string FullName { get; private set; }
        public abstract string Role { get; }
        protected User(int id, string name) { UserId = id; FullName = name; }
        public abstract Form CreateDashboard();
    }

    public class SuperAdmin : User
    {
        public SuperAdmin(int id, string name) : base(id, name) { }
        public override string Role { get { return "SuperAdmin"; } }
        public override Form CreateDashboard() { return new SuperAdminForm(); }
    }

    public class ShopOwner : User
    {
        public string ShopName { get; private set; }
        public ShopOwner(int id, string name, string shop) : base(id, name) { ShopName = shop; }
        public override string Role { get { return "ShopOwner"; } }
        public override Form CreateDashboard() { return new DashboardForm("Shop: " + ShopName); }
    }

    public class Customer : User
    {
        public Customer(int id, string name) : base(id, name) { }
        public override string Role { get { return "Customer"; } }
        public override Form CreateDashboard() { return new DashboardForm("Happy shopping!"); }
    }

    // ---------- Data (all SQL is here) ----------
    public class UserRepository
    {
        public const string ConnectionString =
            @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=ShopEaseDB;Integrated Security=True";

        private static SqlCommand Command(SqlConnection con, string sql, params SqlParameter[] p)
        {
            SqlCommand cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddRange(p);
            con.Open();
            return cmd;
        }

        public User Login(string username, string password, out string error)
        {
            error = "";
            using (SqlConnection con = new SqlConnection(ConnectionString))
            using (SqlCommand cmd = Command(con,
                @"SELECT u.UserId, u.FullName, u.Role, u.Status, s.ShopName
                  FROM Users u LEFT JOIN Shops s ON s.OwnerId = u.UserId
                  WHERE u.Username = @u AND u.PasswordHash = @h",
                new SqlParameter("@u", username),
                new SqlParameter("@h", PasswordHasher.Hash(password))))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                if (!r.Read()) { error = "Wrong username or password."; return null; }
                string status = r["Status"].ToString();
                if (status == "Pending") { error = "Waiting for Super Admin approval."; return null; }
                if (status == "Suspended") { error = "Your account has been suspended."; return null; }

                int id = (int)r["UserId"];
                string name = r["FullName"].ToString();
                string role = r["Role"].ToString();
                if (role == "SuperAdmin") return new SuperAdmin(id, name);
                if (role == "ShopOwner") return new ShopOwner(id, name, r["ShopName"].ToString());
                return new Customer(id, name);
            }
        }

        // column is always a fixed name from our own code, never user input
        public bool Exists(string column, string value)
        {
            string sql = column == "Email"
                ? "SELECT COUNT(*) FROM Users WHERE Email = @v"
                : "SELECT COUNT(*) FROM Users WHERE Username = @v";
            using (SqlConnection con = new SqlConnection(ConnectionString))
            using (SqlCommand cmd = Command(con, sql, new SqlParameter("@v", value)))
                return (int)cmd.ExecuteScalar() > 0;
        }

        public void Register(string name, string username, string password, string email,
                             string phone, string role, string shop, string location)
        {
            string sql = @"SET XACT_ABORT ON; BEGIN TRANSACTION;
                INSERT INTO Users (FullName, Username, PasswordHash, Email, Phone, Role, Status)
                VALUES (@name, @user, @hash, @email, @phone, @role, @status);
                IF @role = 'ShopOwner'
                    INSERT INTO Shops (OwnerId, ShopName, Location) VALUES (SCOPE_IDENTITY(), @shop, @loc);
                COMMIT;";
            using (SqlConnection con = new SqlConnection(ConnectionString))
            using (SqlCommand cmd = Command(con, sql,
                new SqlParameter("@name", name), new SqlParameter("@user", username),
                new SqlParameter("@hash", PasswordHasher.Hash(password)),
                new SqlParameter("@email", email), new SqlParameter("@phone", phone),
                new SqlParameter("@role", role),
                new SqlParameter("@status", role == "ShopOwner" ? "Pending" : "Active"),
                new SqlParameter("@shop", shop), new SqlParameter("@loc", location)))
                cmd.ExecuteNonQuery();
        }

        public DataTable GetUsers(string search, string role)
        {
            using (SqlConnection con = new SqlConnection(ConnectionString))
            using (SqlCommand cmd = Command(con,
                @"SELECT UserId, FullName, Username, Email, Role, Status FROM Users
                  WHERE (FullName LIKE @s OR Username LIKE @s) AND (@r = 'All' OR Role = @r)",
                new SqlParameter("@s", "%" + search + "%"), new SqlParameter("@r", role)))
            {
                DataTable table = new DataTable();
                table.Load(cmd.ExecuteReader());
                return table;
            }
        }

        public bool ChangeStatus(int id, string status)
        {
            using (SqlConnection con = new SqlConnection(ConnectionString))
            using (SqlCommand cmd = Command(con,
                "UPDATE Users SET Status = @s WHERE UserId = @id AND Role <> 'SuperAdmin'",
                new SqlParameter("@s", status), new SqlParameter("@id", id)))
                return cmd.ExecuteNonQuery() > 0;
        }
    }

    // ---------- Login ----------
    public class LoginForm : Form
    {
        private readonly UserRepository repo = new UserRepository();
        private readonly TextBox txtUser, txtPass;
        private readonly Button btnLogin;
        private readonly Label lblMessage;
        private int failed;

        public LoginForm()
        {
            UI.Setup(this, "ShopEase - Login", 380, 435);
            UI.Header(this, "ShopEase", "Mini Marketplace  -  please sign in");
            UI.Add<Label>(this, "Username", 30, 100, 200);
            txtUser = UI.Add<TextBox>(this, "", 30, 124, 320);
            UI.Add<Label>(this, "Password", 30, 160, 200);
            txtPass = UI.Add<TextBox>(this, "", 30, 184, 320);
            txtPass.UseSystemPasswordChar = true;
            CheckBox show = UI.Add<CheckBox>(this, "Show password", 30, 216, 200);
            show.CheckedChanged += (s, e) => txtPass.UseSystemPasswordChar = !show.Checked;
            btnLogin = UI.Button(this, "Login", 30, 250, 320, true);
            lblMessage = UI.Add<Label>(this, "", 30, 295, 320);
            lblMessage.Height = 45;
            lblMessage.ForeColor = Color.Red;
            LinkLabel register = UI.Add<LinkLabel>(this, "New here? Create an account", 30, 355, 320);
            LinkLabel demo = UI.Add<LinkLabel>(this, "UNSAFE login (injection demo)", 30, 390, 320);
            AcceptButton = btnLogin;

            btnLogin.Click += Login_Click;
            register.Click += (s, e) => { using (var f = new RegisterForm()) f.ShowDialog(this); };
            demo.Click += Unsafe_Click;
        }

        private void Login_Click(object sender, EventArgs e)
        {
            if (txtUser.Text.Trim() == "" || txtPass.Text == "")
            {
                lblMessage.Text = "Please enter both username and password.";
                return;
            }
            try
            {
                string error;
                User user = repo.Login(txtUser.Text.Trim(), txtPass.Text, out error);
                if (user == null)
                {
                    failed++;
                    lblMessage.Text = error + " (attempt " + failed + " of 3)";
                    txtPass.Clear();
                    if (failed >= 3)
                    {
                        btnLogin.Enabled = false;
                        lblMessage.Text = "Too many failed attempts. Restart the application.";
                    }
                    return;
                }
                failed = 0;
                Session.CurrentUser = user;
                Form dashboard = user.CreateDashboard(); // polymorphism
                dashboard.FormClosed += (s, a) =>
                {
                    Session.Logout();
                    txtUser.Clear(); txtPass.Clear(); lblMessage.Text = "";
                    Show();
                    txtUser.Focus();
                };
                dashboard.Show();
                Hide();
            }
            catch (SqlException ex) { MessageBox.Show("Database error: " + ex.Message); }
        }

        // WRONG ON PURPOSE (section 9.8 demo only). Try username:  admin' --
        private void Unsafe_Click(object sender, EventArgs e)
        {
            string sql = "SELECT FullName FROM Users WHERE Username = '" + txtUser.Text +
                         "' AND PasswordHash = '" + PasswordHasher.Hash(txtPass.Text) + "'";
            try
            {
                using (SqlConnection con = new SqlConnection(UserRepository.ConnectionString))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();
                    object name = cmd.ExecuteScalar();
                    MessageBox.Show(sql + "\n\n" + (name == null ? "Login refused." : "Logged in as " + name));
                }
            }
            catch (SqlException ex) { MessageBox.Show(ex.Message); }
        }
    }

    // ---------- Registration ----------
    public class RegisterForm : Form
    {
        private readonly UserRepository repo = new UserRepository();
        private readonly ErrorProvider errors = new ErrorProvider();
        private readonly TextBox name, user, pass, confirm, email, phone, shop, location;
        private readonly ComboBox role;
        private readonly GroupBox grpShop;

        public RegisterForm()
        {
            UI.Setup(this, "ShopEase - Register", 460, 540);
            UI.Text(this, "Create a new account", 26, 18, 15, UI.Navy, true);
            name = Field(this, "Full name", 70);
            user = Field(this, "Username", 105);
            email = Field(this, "Email", 140);
            phone = Field(this, "Phone", 175);
            pass = Field(this, "Password", 210);
            confirm = Field(this, "Confirm password", 245);
            pass.UseSystemPasswordChar = confirm.UseSystemPasswordChar = true;
            UI.Add<Label>(this, "Register as", 30, 283, 125);
            role = UI.Add<ComboBox>(this, "", 160, 280, 260);
            role.DropDownStyle = ComboBoxStyle.DropDownList;
            role.Items.AddRange(new object[] { "Customer", "ShopOwner" });

            grpShop = UI.Add<GroupBox>(this, "Shop details (only for Shop Owners)", 20, 325, 420);
            grpShop.Height = 115;
            shop = Field(grpShop, "Shop name", 35);
            location = Field(grpShop, "Location", 75);
            role.SelectedIndexChanged += (s, e) => grpShop.Enabled = role.Text == "ShopOwner";
            role.SelectedIndex = 0;
            grpShop.Enabled = false;

            UI.Button(this, "Register", 95, 470, 130, true).Click += Register_Click;
            UI.Button(this, "Cancel", 240, 470, 130, false).Click += (s, e) => Close();
        }

        private static TextBox Field(Control parent, string label, int y)
        {
            int offset = parent is GroupBox ? 20 : 0;
            UI.Add<Label>(parent, label, 30 - offset, y + 3, 125);
            return UI.Add<TextBox>(parent, "", 160 - offset, y, 260);
        }

        private bool Check(Control c, bool valid, string message)
        {
            errors.SetError(c, valid ? "" : message);
            return valid;
        }

        private void Register_Click(object sender, EventArgs e)
        {
            bool owner = role.Text == "ShopOwner";
            // single & so that every field gets checked
            bool ok = Check(name, name.Text.Trim() != "", "Required")
                & Check(user, user.Text.Trim().Length >= 3, "At least 3 characters")
                & Check(pass, pass.Text.Length >= 4, "At least 4 characters")
                & Check(confirm, confirm.Text == pass.Text, "Passwords do not match")
                & Check(email, System.Text.RegularExpressions.Regex.IsMatch(email.Text.Trim(),
                        @"^[^@\s]+@[^@\s]+\.[^@\s]+$"), "Invalid email")
                & Check(phone, System.Text.RegularExpressions.Regex.IsMatch(phone.Text.Trim(),
                        @"^01\d{9}$"), "11 digits starting with 01")
                & Check(shop, !owner || shop.Text.Trim() != "", "Required")
                & Check(location, !owner || location.Text.Trim() != "", "Required");
            if (!ok) return;

            try
            {
                if (!Check(user, !repo.Exists("Username", user.Text.Trim()), "Username already taken")) return;
                if (!Check(email, !repo.Exists("Email", email.Text.Trim()), "Email already registered")) return;

                repo.Register(name.Text.Trim(), user.Text.Trim(), pass.Text, email.Text.Trim(),
                    phone.Text.Trim(), role.Text, shop.Text.Trim(), location.Text.Trim());
                MessageBox.Show(owner ? "Account created. Wait for Super Admin approval."
                                      : "Account created. You can log in now.");
                Close();
            }
            catch (SqlException ex) { MessageBox.Show("Database error: " + ex.Message); }
        }
    }

    // ---------- Dashboards ----------
    public class DashboardForm : Form
    {
        public DashboardForm(string info)
        {
            UI.Setup(this, "ShopEase - " + Session.CurrentUser.Role, 480, 220);
            UI.Header(this, "Welcome, " + Session.CurrentUser.FullName, Session.CurrentUser.Role + " Dashboard");
            UI.Text(this, info, 25, 105, 12, UI.Navy, true);
            UI.Button(this, "Logout", 25, 155, 120, true).Click += (s, e) => Close();
        }
    }

    public class SuperAdminForm : Form
    {
        private readonly UserRepository repo = new UserRepository();
        private readonly TextBox search;
        private readonly ComboBox filter;
        private readonly DataGridView grid;
        private Label stats;

        public SuperAdminForm()
        {
            UI.Setup(this, "ShopEase - Super Admin", 900, 540);
            Panel header = UI.Header(this, "Welcome, " + Session.CurrentUser.FullName, "Super Admin Dashboard");
            UI.Button(header, "Logout", 780, 22, 100, false).Click += (s, e) => Close();
            stats = UI.Text(this, "", 15, 95, 11, UI.Navy, true);
            UI.Add<Label>(this, "Search", 15, 138, 55);
            search = UI.Add<TextBox>(this, "", 75, 135, 220);
            UI.Add<Label>(this, "Role", 320, 138, 40);
            filter = UI.Add<ComboBox>(this, "", 365, 135, 140);
            filter.DropDownStyle = ComboBoxStyle.DropDownList;
            filter.Items.AddRange(new object[] { "All", "SuperAdmin", "ShopOwner", "Customer" });
            filter.SelectedIndex = 0;

            grid = UI.Add<DataGridView>(this, "", 15, 175, 870);
            grid.Height = 300;
            grid.BackgroundColor = Color.White;
            grid.RowHeadersVisible = false;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.CellFormatting += (s, e) =>
            {
                if (Convert.ToString(grid.Rows[e.RowIndex].Cells["Status"].Value) == "Pending")
                    e.CellStyle.BackColor = Color.LightYellow;
            };

            UI.Button(this, "Approve / Activate", 15, 490, 160, false).Click += (s, e) => ChangeStatus("Active");
            UI.Button(this, "Suspend", 190, 490, 120, false).Click += (s, e) => ChangeStatus("Suspended");

            search.TextChanged += (s, e) => LoadUsers();
            filter.SelectedIndexChanged += (s, e) => LoadUsers();
            Load += (s, e) => LoadUsers();
        }

        private void LoadUsers()
        {
            try
            {
                grid.DataSource = repo.GetUsers(search.Text.Trim(), filter.Text);
                DataTable all = repo.GetUsers("", "All");
                stats.Text = "Users: " + all.Rows.Count + "      Pending approvals: "
                    + all.Select("Status = 'Pending'").Length;
            }
            catch (SqlException ex) { MessageBox.Show("Database error: " + ex.Message); }
        }

        private void ChangeStatus(string status)
        {
            if (grid.CurrentRow == null) { MessageBox.Show("Select a user first."); return; }
            int id = (int)grid.CurrentRow.Cells["UserId"].Value;
            string name = grid.CurrentRow.Cells["FullName"].Value.ToString();
            if (MessageBox.Show("Set " + name + " to '" + status + "'?", "Confirm",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                if (repo.ChangeStatus(id, status)) LoadUsers();
                else MessageBox.Show("The Super Admin account cannot be changed.");
            }
            catch (SqlException ex) { MessageBox.Show("Database error: " + ex.Message); }
        }
    }
}
