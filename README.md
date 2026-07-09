# PeerMarking

A modern web-based **Peer Marking Management System** built with **ASP.NET Core (.NET 9)** and **SQL Server**. The system streamlines the peer assessment process by allowing lecturers to create marking activities, students to evaluate their peers, and administrators to manage users and assessment data efficiently.

---

## 📖 Project Description

PeerMarking is designed to simplify and automate peer assessment in educational institutions. It provides a secure platform where lecturers can create assessments, students can submit peer evaluations, and administrators can monitor and manage the overall process.

The application follows modern software development practices using **ASP.NET Core MVC**, **Entity Framework Core**, and **SQL Server**, providing a scalable and maintainable architecture.

---

## ✨ Features

* User authentication and authorization
* Student, Lecturer, and Administrator roles
* Course and module management
* Peer assessment creation
* Student peer evaluation submission
* Assessment result management
* Dashboard with assessment overview
* Secure database integration using Entity Framework Core
* Responsive user interface
* Input validation and error handling

---

## 📷 Screenshots

Add screenshots of your application here.

### Login Page

![Login](docs/screenshots/login.png)

### Dashboard

![Dashboard](docs/screenshots/dashboard.png)

### Peer Assessment

![Peer Assessment](docs/screenshots/assessment.png)


---

## 🛠 Technologies Used

### Backend

* ASP.NET Core (.NET 9)
* C#
* Entity Framework Core
* SQL Server

### Frontend

* Razor Views
* HTML5
* CSS3
* Bootstrap 5
* JavaScript

### Development Tools

* Visual Studio 2022
* SQL Server Management Studio (SSMS)
* Git
* GitHub

---

## 📂 Project Structure

```text
PeerMarking
│
├── Controllers/
├── Models/
├── Views/
├── Data/
├── Services/
├── ViewModels/
├── wwwroot/
│   ├── css/
│   ├── js/
│   └── images/
├── Migrations/
├── docs/
│   └── screenshots/
├── appsettings.json
├── Program.cs
└── README.md
```

---

## 🚀 Installation

### 1. Clone the repository

```bash
git clone https://github.com/your-username/PeerMarking.git
```

### 2. Navigate to the project

```bash
cd PeerMarking
```

### 3. Restore NuGet packages

```bash
dotnet restore
```

---

## 🗄 Database Setup

### Configure SQL Server

Open **appsettings.json** and update the connection string.

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=YOUR_SERVER;Database=PeerMarking;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;"
}
```

### Apply Entity Framework migrations

```bash
dotnet ef database update
```

If there are no migrations yet:

```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

---

## ▶ Running the Application

Run the application using:

```bash
dotnet run
```

Or launch it directly from **Visual Studio 2022** by pressing **F5**.

The application will be available at:

```
https://localhost:xxxx
```

or

```
http://localhost:xxxx
```

---

## 📦 Prerequisites

Before running the project, ensure you have:

* .NET 9 SDK
* SQL Server
* Visual Studio 2022 (recommended)
* Git

---

## 🔒 Authentication

The system supports role-based access control.

Typical roles include:

* Administrator
* Lecturer
* Student

---

## 🤝 Contributing

Contributions are welcome.

1. Fork the repository.
2. Create a new feature branch.
3. Commit your changes.
4. Push your branch.
5. Open a Pull Request.

---

## 📄 License

This project is licensed under the MIT License. Feel free to use, modify, and distribute it in accordance with the license terms.

---

## 👨‍💻 Author

Developed by **Thilina Thushantha**

* GitHub: https://github.com/tthushantha
* LinkedIn: https://www.linkedin.com/in/thilina-thushantha

---

## ⭐ Support

If you find this project useful, please consider giving it a ⭐ on GitHub.
