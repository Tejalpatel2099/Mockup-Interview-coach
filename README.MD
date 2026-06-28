# MockUp

AI-powered mock interview coach for students. Turn a job listing into the exact mock interview practice you need to win the real interview. The objective is to help customers practice with tailored interview content generated with the submitted company name, job title, job description, resume, and optional cover letter , while providing the option to answer practice questions and receive feedback.

The system delivers value through subscription-based access levels. Customers belong to a tier and obtain services or products according to the monthly limits and availability configured for that tier.

## Team

- Alexander Picon
- Tejal Patel
- Timothy Lee
- Mariana Marquez

# SaaS Model
## Customer
Customers are users of the platform with the following capabilities:
- create an account with username/password or Google OAuth
- log in and log out with cookie-based authentication
- choose or update a subscription tier
- update and delete their profile
- browse available services/products and monthly usage limits
- start an interview prep request using a job description, resume, and optional cover letter or job listing URL
- view generated interview prep, interview history, and transaction history
- submit practice answers for AI feedback
- transcribe spoken practice answers using browser speech recognition when supported


Customer data supports Create, Retrieve, Update, and soft Delete. Deleted customers are excluded from normal lookup, login, and admin customer views

## Subscription Tiers
Each customer belongs to one of the following tiers:
- Freemium
- Limited
- Premium

These tiers determine what features, services, or usage levels are available. Monthly limits are stored per tier and service

## Service Provider
The Service Provider is the platform owner/admin with the following capabilities:

- log in with a configured admin username and password
- view active customers
- view transactions
- view and edit service/product offerings, availability, and tier limits
- monitor platform activity through dashboard counts

## Services or Products

The platform offers different services/products that customers can obtain through their subscription, such as:
- Job Summary and Key Themes
- Company Brief
- Elevator Pitch
- Fit Analysis
- Practice Questions
- Questions to Ask the Interviewer
- Resume Talking Points
- Practice Answer Feedback

Each service/product will include properties such as:
- name
- description
- category
- value
- premium-only flag
- availability
- monthly limits by tier

## Transactions
Whenever a customer obtains a service/product, the action is recorded as a Transaction. This allows the system to track what each customer has obtained, enforce monthly usage limits, and enable the admin to review platform usage.

Transactions include the customer, service/product, interview request, date, quantity, and tier at time. Account deletion preserves transaction rows while removing private customer data.

Transaction functionality: Create, Read

Services/Products support admin Read and Update, including activation/deactivation and tier limit edits 

# Features
## Customer-facing
- **Job Listing Analysis** — Implemented as Job Summary and Key Themes for pasted job descriptions
- **Company Research** — Implemented as a model-generated company brief based on provided company and role context
- **Interview Plan** — Implemented through selectable prep services: elevator pitch, fit analysis, practice questions, interviewer questions, and resume talking points
- **Interview practice** — Implemented through browser speech recognition on the prep page for practice answers
- **Feedback on answered questions** — Implemented as per-question AI practice answer feedback grounded in the provided job description and resume, with strengths and improvements to be made

## Admin-facing
- View active customers
- View all transactions
- View and update service/product catalog
- Activate/deactivate services and update tier monthly limits
- Monitor customer and transaction counts on the admin dashboard

# Tech Stack
- **Frontend/UI:** Blazor Server, Razor Components, Bootstrap/CSS
- **Backend:** ASP.NET Core 8 (C#)
- **API Layer:** ASP.NET Core Controllers for auth, account deletion, customer profile, services, and transactions
- **Authentication:** ASP.NET Core cookie authentication with optional Google OAuth
- **Dependency Injection:** built-in .NET DI
- **AI:** OpenAI .NET SDK using `gpt-4o-mini`
- **Relational Database:** MySQL via MySqlConnector
- **NoSQL Database:** MongoDB.Driver with MongoDB Atlas-compatible configuration
- **File Parsing:** UglyToad.PdfPig and DocumentFormat.OpenXml for resume and cover-letter extraction
- **Deployment:** Azure App Service
- **Database Hosting:** Azure Database for MySQL Flexible Server

# Data Storage
## Relational Database — MySQL
Used for structured operational data:

- active and soft-deleted customers
- customer external login links
- services/products catalog
- subscription tiers
- tier service limits
- transactions
- interview requests with uploaded resume and optional cover letter blobs

## NoSQL Database — MongoDB Atlas
Used for flexible or document-based data:

- AI-generated interview prep result documents
- selected service IDs and generated output sections
- practice-answer feedback attempts
- saved answer feedback metadata such as strengths, improvements and example phrasing

# Current Data Persistence and Deployment Setup
## Azure App Service Deployment
- The MockUp project is designed to run on Azure App Service
- Azure Database for MySQL Flexible Server stores relational application data
- App Service configuration must define `ConnectionStrings:DefaultConnection` with the Azure MySQL connection string
- App Service configuration also supplies feature-dependent settings such as OpenAI, MongoDB, Google OAuth, and admin credentials
- Migration scripts in `MockUp/Migrations` create and seed the MySQL schema; the app also creates the interview request and legacy prep-result tables at startup outside the Testing environment
- Azure networking and firewall rules must allow the App Service to communicate with the MySQL server

## Local Development
- The MockUp project is run locally using `ASPNETCORE_ENVIRONMENT=Development`
- In Development, the app loads a `.env` file automatically
- The `.env` file provides configuration values for the MySQL connection string and any feature-dependent settings such as OpenAI, MongoDB, Google OAuth, and admin credentials
## Local Environment Configuration

Local development requires a `.env` file in the project environment

Required local configuration values:
```env
ConnectionStrings__DefaultConnection=Server=<server>;Port=<port>;Database=<database>;User ID=<user_name>;Pwd=<password>;SslMode=Required;

Admin__Username=<admin_username>
Admin__Password=<admin_password>

OPENAI_API_KEY=<openai_api_key>

MongoDb__ConnectionString=mongodb+srv://<user>:<password>@<app_name>.tlcmbkm.mongodb.net/?appName=<app_name>
MongoDb__DatabaseName=<database_name>
MongoDb__InterviewPrepResultsCollection=<InterviewPrepResults_collection_name>
MongoDb__PracticeAnswerFeedbackCollection=<PracticeAnswerFeedbackCollection_collection_name>

Authentication__Google__ClientId=<google_client_id>
Authentication__Google__ClientSecret=<google_client_secret>

Authentication__LinkedIn__ClientId=<linkedin_client_id>
Authentication__LinkedIn__ClientSecret=<linkedin_client_secret>
```

# External Internet Services
1. **OpenAI API**
   - Generating interview questions
   - Summarizing job listings
   - Generating company research briefs
   - Producing practice answer feedback

2. **Google OAuth API**
   - Supporting Google OAuth sign-up and sign-in

3. **LinkedIn OAuth API**
   - Supporting LinkedIn OAuth sign-up and sign-in

4. **Google Favicon API**
   - Loading company favicons on dashboard, interview history, and interview preparation pages
   - Uses `https://www.google.com/s2/favicons`

5. **Browser Web Speech API**
   - Transcribing spoken practice answers in browsers that support `SpeechRecognition` or `webkitSpeechRecognition`
  

# Authentication Approach
Full authentication is out of scope for the MVP
Authentication is implemented with ASP.NET Core cookie authentication

## Customer login
Customers log in with:
- username
- password
- Google OAuth
- LinkedIn OAuth

## Admin login
Admin logs in through the same login form with credentials supplied by configuration

For local development, set the admin credentials with environment variables before running the app:
```powershell
$env:ASPNETCORE_ENVIRONMENT="Development"
$env:Admin__Username="<admin_username>"
$env:Admin__Password="<admin_password>"

dotnet run --project .\MockUp\MockUp.csproj --launch-profile http
```

# Unit Tests and Coverage
The repository includes unit tests for the MockUp application. Open PowerShell in the repository root and run the following command to view the HTML coverage report in your browser:

```powershell
Invoke-Item .\coveragereport\index.html
```

If Visual Studio coverage tools are not available, a readable coverage report generated with ReportGenerator from the Cobertura output of `dotnet test` is included in the repository.
