# Publishing to GitHub

1. Create an **empty** repository on GitHub (no README, .gitignore or license), for example `clinic-appointment-scheduling-portal`.
2. From the project folder:

```bash
git init -b main            # skip if the folder already has a .git directory
git add .
git commit -m "Clinic Appointment Scheduling Portal"
git remote add origin https://github.com/<your-username>/clinic-appointment-scheduling-portal.git
git push -u origin main
```

3. Open the **Actions** tab. The CI workflow builds the API, runs the SQL Server integration tests, and builds and tests the portal.
