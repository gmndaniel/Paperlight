# Paperlight publishing

Before publishing the web edition to GitHub Pages, run `git fetch origin main` and then `python scripts/bump_web_version.py` from the repository root. Include the resulting `docs/index.html` change in the deployment. The script increments the patch from `origin/main` and updates the JavaScript and CSS cache keys.

After pushing, verify that the new version appears under the logo and in About on the live site. Windows releases use `source/version.txt` and follow the release steps in the README.
