# Test Report

**Application:** https://taskapp-management.onrender.com

| # | Area | Test case | Expected result | Result |
|---|---|---|---|---|
| 1 | Authentication | Sign up and log in with valid details | Account is created and dashboard opens | Pass |
| 2 | Authentication | Log in with a wrong password | Error message, no access | Pass |
| 3 | Authentication | Use an email that is already registered | Registration is rejected | Pass |
| 4 | Authentication | Log out, then open /Tasks directly | Redirected to the login page | Pass |
| 5 | Authentication | Reset a forgotten password (local) | Reset link works | Pass |
| 6 | GST | Enter a badly formatted GSTIN | Rejected with a message | Pass |
| 7 | GST | Enter a wrong CAPTCHA | A new CAPTCHA is shown | Pass |
| 8 | GST | Wait more than 5 minutes before submitting | Session expired message, user can retry | Pass |
| 9 | GST | Look up a real GSTIN on the live site | Details are filled in from the portal | Pass |
| 10 | GST | Cancel on the CAPTCHA or review screen | No company is created | Pass |
| 11 | GST | Register the same GSTIN again | Rejected as already registered | Pass |
| 12 | Hierarchy | Admin adds Manager, Team Lead and Employee | Accounts are created with reporting lines | Pass |
| 13 | Hierarchy | Set a reporting cycle | Rejected by the server | Pass |
| 14 | Hierarchy | Employee opens /Employees | Access denied | Pass |
| 15 | Tasks | Team Lead assigns a task to an Employee | Task appears for the Employee | Pass |
| 16 | Tasks | Employee updates the task status | New status is saved | Pass |
| 17 | Tasks | Set a past due date on an open task | Task is counted as overdue | Pass |
| 18 | Tenant isolation | Company B user opens a Company A task by its ID | Task is not shown | Pass |
| 19 | Responsive UI | Use the main pages at phone and tablet width | No sideways scrolling, forms are usable | Pass |

## Known limitations

- The GST lookup reads the public GST portal page through an automated browser. It is not an official API and can stop working if the page changes.
- Only 2 GST lookups can run at the same time, and a CAPTCHA session lasts 5 minutes.
- Employees are added with a temporary password. No invitation email is sent.