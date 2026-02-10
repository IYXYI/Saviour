# GitHub Actions CI/CD Pipeline Documentation

## Overview

The Saviour project includes a comprehensive GitHub Actions automation suite with three primary workflows and dependency management:

1. **CI/CD Pipeline** (`ci-cd.yml`) - Main build, test, and packaging workflow
2. **Release Automation** (`release.yml`) - Automated GitHub release creation
3. **Code Analysis** (`analysis.yml`) - Security scanning and code quality checks
4. **Dependabot** (`dependabot.yml`) - Automated dependency updates

## Workflows

### 1. CI/CD Pipeline (`ci-cd.yml`)

**Trigger Events:**
- On every push to `main` branch
- On every pull request to `main` branch
- Manual trigger via GitHub Actions UI

**Environment:**
- OS: Windows Server 2022 (`windows-latest`)
- .NET: 7.x with cache enabled
- Runtime: win-x64 (self-contained)

**Jobs:**

#### Job 1: Build and Test (`build-and-test`)
Runs on every push/PR to verify code quality and functionality.

**Steps:**
1. Checkout code with full git history
2. Set up .NET 7.x runtime
3. Restore NuGet packages (with caching)
4. Build solution in Release configuration
5. Enable code analysis (EnforceCodeStyleInBuild)
6. Run StyleCop code style checks
7. Verify code formatting rules
8. Execute all unit tests
9. Generate test reports
10. Publish test results to GitHub
11. Upload build logs on failure
12. Cache NuGet packages for next run

**Artifacts:**
- Test results (in Actions tab)
- Build logs (on error)

**Timeout:** 20 minutes

#### Job 2: Publish and Package (`publish-and-package`)
Runs after build succeeds, creates distributable artifacts.

**Depends On:** `build-and-test` job

**Steps:**
1. Checkout code
2. Set up .NET 7.x
3. Restore NuGet packages
4. Build in Release configuration
5. Build for release verification
6. Publish self-contained EXE:
   - Target: `win-x64` (Windows x64)
   - Options:
     - `PublishSingleFile=true` - Single executable file
     - `PublishReadyToRun=true` - Ahead-of-time compilation
     - `IncludeNativeLibrariesForSelfExtract=true` - Embedded runtime
   - Output: `./publish/Saviour/`
7. Compress published files to ZIP archive
8. Generate README for distribution package
9. Create VERSION.txt with build metadata
10. Verify ZIP integrity
11. Report file size and artifact info
12. Upload artifact (90-day retention):
    - Name: `Saviour-portable-exe`
    - Contains: ZIP file with portable executable
13. Secondary backup upload (30-day retention)
14. Create deployment summary

**Artifacts:**
- `Saviour-portable-exe` - Distributable ZIP file (90 days)
- Test results and logs

**Output:**
```
Saviour-win-x64-[run-number].zip
├── Saviour.exe (self-contained executable)
├── README.txt (usage instructions)
└── VERSION.txt (build metadata)
```

**Timeout:** 20 minutes per step

#### Job 3: Generate Summary (`generate-summary`)
Creates build summary and documentation.

**Depends On:** `publish-and-package` job

**Steps:**
1. Checkout code
2. Create build summary markdown
3. Report all job statuses (success/failure)
4. List downloadable artifacts
5. Provide links to GitHub documentation
6. Publish summary to Actions workflow

**Output:**
- Workflow run summary (visible in Actions tab)
- Artifact download instructions

---

### 2. Release Automation (`release.yml`)

**Trigger Event:**
- On push of version tags matching pattern: `v[0-9]+.[0-9]+.[0-9]+`
- Example: `v1.0.0`, `v2.1.3`, `v1.0.0-beta`

**Usage:**
```bash
# Create and push a version tag
git tag -a v1.0.0 -m "Release version 1.0.0"
git push origin v1.0.0
```

**Environment:**
- OS: Windows Server 2022
- .NET: 7.x
- Output: GitHub Release with artifacts

**Jobs:**

#### Job: Create Release (`create-release`)

**Steps:**
1. Checkout code with full history
2. Set up .NET 7.x
3. Extract version from tag name (v1.0.0 → 1.0.0)
4. Build solution
5. Publish self-contained portable EXE
6. Create distribution package ZIP
7. Generate release notes:
   - Version information
   - Download instructions
   - Feature list
   - System requirements
   - Documentation links
8. Create GitHub Release with:
   - Release name: `Release v1.0.0`
   - Release notes from file
   - Attached artifacts
   - Draft: false
   - Prerelease: auto-detect from version
9. Publish release summary to workflow

**Artifacts Created:**
- `Saviour-[version]-win-x64.zip` - Portable executable
- Release notes markdown
- GitHub Release page

**Example Release Page:**
```
Release v1.0.0
├── Release Notes (with features, requirements)
├── Download: Saviour-1.0.0-win-x64.zip
└── Links to documentation
```

**Timeout:** 20 minutes per build step

---

### 3. Code Analysis (`analysis.yml`)

**Trigger Events:**
- On every push to `main`
- On every pull request to `main`
- Weekly schedule (Sundays at 00:00 UTC)

**Environment:**
- Build OS: Ubuntu latest (for CodeQL)
- Analysis OS: Windows latest (for metrics)
- .NET: 7.x

**Jobs:**

#### Job 1: CodeQL Analysis (`codeql`)
Security scanning using GitHub CodeQL.

**Steps:**
1. Checkout code with full history
2. Set up .NET 7.x
3. Initialize CodeQL
4. Build solution
5. Run CodeQL analysis
6. Upload results to GitHub Security tab

**Results:**
- Found in: Security → Code scanning alerts
- Scans for: Security vulnerabilities, code quality issues
- Frequency: On push, PR, and weekly

#### Job 2: Dependency Vulnerability Check (`dependency-check`)
Checks NuGet packages for known vulnerabilities.

**Steps:**
1. Checkout code
2. Set up .NET 7.x
3. List all NuGet packages (including transitive)
4. Restore packages (triggers security scan)
5. Check for known vulnerabilities
6. Report results to workflow summary

**Results:**
- Package list in step summary
- Vulnerability warnings (if any)
- Dependency tree analysis

#### Job 3: Code Metrics (`metrics`)
Analyzes codebase size, structure, and quality metrics.

**Steps:**
1. Checkout code
2. Set up .NET 7.x
3. Calculate code metrics:
   - Count C# source files
   - Count lines of code (src/)
   - Count documentation lines
4. Count projects and modules
5. Count test scenarios
6. Validate architecture:
   - Layer separation
   - Project dependencies
   - Design patterns

**Metrics Collected:**
- Total C# source files
- Total lines of production code
- Total lines of documentation
- Number of projects/modules
- Number of test scenarios
- Architecture validation

**Example Output:**
```markdown
## Code Metrics Summary

### Source Code
- C# Source Files: 12
- Lines of Code: 2,400
- Projects/Modules: 4
- Test Scenarios: 5

### Documentation
- Documentation Lines: 2,450
- Guide Documents: 5

### Project Structure
- Monitoring Module: Real-time crash detection
- Assembly Module: ILSpy decompilation
- Console UI: Interactive interface
- Test App: Crash scenarios
```

---

## Dependabot Configuration (`dependabot.yml`)

**Purpose:** Automated dependency and GitHub Actions updates.

**Settings:**

### NuGet Updates
- **Schedule:** Weekly on Mondays at 09:00 UTC
- **Open PRs:** Maximum 10
- **Commit prefix:** `chore(deps):`
- **Behavior:**
  - Includes scope in commit message
  - Ignores major version updates (require manual review)
  - Allows all dependency types (direct and transitive)

### GitHub Actions Updates
- **Schedule:** Weekly on Mondays at 10:00 UTC
- **Open PRs:** Maximum 5
- **Commit prefix:** `ci(actions):`
- **Behavior:**
  - Updates action versions to latest
  - Maintains workflow compatibility

**Pull Requests:**
- Automatically created for each update
- All PRs assigned to repository owner for review
- Can be merged directly if all checks pass
- Failed updates require investigation

---

## Workflow Interaction Diagram

```
┌─────────────────────────────────────┐
│  Push to main or PR created         │
└──────────────┬──────────────────────┘
               │
               ▼
    ┌──────────────────────┐
    │  CI/CD Pipeline      │
    │  - Build & Test      │
    │  - Code Analysis     │
    │  - Create Artifacts  │
    └──────────────────────┘
               │
               ├─ (on success) ▶ Publish & Package
               │              └─ Create Artifacts (90-day)
               │
               └─ (always) ▶ Generate Summary

┌─────────────────────────────────────┐
│  Push version tag (v1.0.0)          │
└──────────────┬──────────────────────┘
               │
               ▼
    ┌──────────────────────┐
    │  Release Automation  │
    │  - Build             │
    │  - Package           │
    │  - Create Release    │
    │  - Upload Artifacts  │
    └──────────────────────┘

┌─────────────────────────────────────┐
│  Any push/PR or weekly schedule     │
└──────────────┬──────────────────────┘
               │
               ▼
    ┌──────────────────────┐
    │  Code Analysis       │
    │  - CodeQL Scan       │
    │  - Dependency Check  │
    │  - Metrics Collection│
    └──────────────────────┘

┌─────────────────────────────────────┐
│  Weekly dependency check            │
└──────────────┬──────────────────────┘
               │
               ▼
    ┌──────────────────────┐
    │  Dependabot Creates  │
    │  - NuGet PR (if new) │
    │  - Actions PR (if new)│
    └──────────────────────┘
```

---

## Accessing Workflow Results

### CI/CD Pipeline Results
1. Navigate to: Repository → Actions tab
2. Click on the workflow run
3. View step details, logs, and test results
4. Download artifacts in "Artifacts" section

### Code Analysis Results
1. **CodeQL Alerts:** Security tab → Code scanning alerts
2. **Workflow Summary:** Actions tab → Specific run → Summary section

### Release Pages
1. Navigate to: Repository → Releases
2. Each version tag creates a release page
3. Download artifacts directly from release

### Dependabot Updates
1. Navigate to: Pull requests tab
2. Filter by label: `dependencies`
3. Review and merge Dependabot PRs

---

## Artifact Management

### Artifact Retention

| Artifact | Retention | Purpose |
|----------|-----------|---------|
| Saviour-portable-exe | 90 days | Primary distribution |
| Saviour-portable-exe-backup | 30 days | Backup redundancy |
| Release artifacts | Indefinite | GitHub Release downloads |
| Test results | 30 days | CI/CD verification |
| Build logs | 7 days (on error) | Debugging |

### Downloading Artifacts

**From CI/CD Pipeline:**
1. Actions tab → Specific run
2. Scroll to "Artifacts" section
3. Click "Saviour-portable-exe" to download ZIP

**From GitHub Release:**
1. Releases page
2. Click on release version
3. Download ZIP file directly

---

## Triggering Workflows Manually

### CI/CD Pipeline
1. Go to: Actions tab → CI/CD Pipeline workflow
2. Click "Run workflow"
3. Select branch: `main`
4. Click "Run workflow"

### Creating a Release
```bash
# 1. Create annotated tag
git tag -a v1.0.0 -m "Release version 1.0.0"

# 2. Push tag to GitHub
git push origin v1.0.0

# Release workflow automatically triggers
# Results visible in GitHub Releases page
```

---

## Troubleshooting

### Build Failures
1. Check Actions tab for failure details
2. View step logs to identify error
3. Common causes:
   - NuGet package restore issues
   - .NET SDK version mismatch
   - Code style/formatting violations
   - Test failures

### Artifact Upload Issues
1. Verify ZIP file created successfully (check logs)
2. Ensure sufficient storage quota
3. Check artifact retention policies

### CodeQL Analysis Issues
1. Requires appropriate repository permissions
2. May be disabled on private repos without GitHub Enterprise
3. Check code isn't too large for analysis

### Dependabot Not Creating PRs
1. Verify `.github/dependabot.yml` is valid YAML
2. Check repository settings → Code security & analysis → Dependabot
3. May have rate limits if many updates queued

---

## Best Practices

1. **Review Pull Requests:** Always review and test PRs before merging
2. **Monitor Artifacts:** Periodically clean up old artifacts to save storage
3. **Handle Dependabot Updates:** Review security updates first, then features
4. **Use Release Tags:** Always tag releases with semantic versioning (v1.0.0)
5. **Check Workflows:** Before making breaking changes, review CI/CD setup

---

## Next Steps

1. **Monitor First Build:** Watch the first CI/CD run complete
2. **Create First Release:** Create a test release with `git tag v0.9.0 && git push origin v0.9.0`
3. **Review Code Analysis:** Check results in Security → Code scanning alerts
4. **Setup Branch Protection:** Configure GitHub to require workflow checks before merge
5. **Download Artifacts:** Test downloading and running portable EXE from artifacts

---

## Additional Resources

- [GitHub Actions Documentation](https://docs.github.com/en/actions)
- [Workflow Syntax](https://docs.github.com/en/actions/using-workflows/workflow-syntax-for-github-actions)
- [CodeQL Documentation](https://codeql.github.com/docs/)
- [Dependabot Documentation](https://docs.github.com/en/code-security/dependabot)
