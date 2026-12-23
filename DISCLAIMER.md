# NullWave - Disclaimer & Terms of Use

NullWave is free, open-source software provided "as is", without warranty of any kind,
express or implied, including but not limited to the warranties of merchantability,
fitness for a particular purpose, and non-infringement.

NullWave has no accounts, no cloud library and no tracking. It is meant for music you own or have the
right to download.

## User Responsibility

By using NullWave, you agree that:

1. **You are solely responsible** for how you use this software, including any content
   you download, stream, organize, or interact with through it.

2. **You are solely responsible** for obtaining any API keys you configure in this
   application, and for complying with the terms of service of any third-party
   platform (YouTube, Spotify, SoundCloud, etc.).

3. **You are solely responsible** for ensuring your use of NullWave complies with
   all applicable local, national, and international laws, including copyright law.

4. **The author(s) of NullWave are not liable** for any damages, data loss, legal
   consequences, or other harm arising from your use of this software.

5. **NullWave does not endorse or facilitate** copyright infringement. Any downloading
   functionality is intended solely for content you have the legal right to download.

## No Warranty

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND. THE AUTHOR(S) SHALL
NOT BE HELD LIABLE FOR ANY CLAIM, DAMAGES, OR OTHER LIABILITY ARISING FROM THE USE
OF THIS SOFTWARE.

## Third-Party Services

NullWave interacts with third-party APIs (YouTube Data API) and public web pages (Spotify, SoundCloud).
Use of these services is governed by their respective terms of service. The
author(s) of NullWave have no affiliation with these services.

## Third-Party Plugins

NullWave loads bundled plugins (Radio Browser, OpenWeather and others) and user-installed plugins from `<data directory>/plugins/`. Except for store plugins, which run in a separate process, plugins run in-process with NullWave's own privileges; `AssemblyLoadContext` isolation is not a security sandbox. By installing plugins you accept that:

1. **Plugins are not developed or maintained by ZenQuant** unless explicitly marked as "Official" or "Verified"
2. **You will install plugins at your own risk** - ZenQuant is not liable for damages, data loss, or security breaches caused by third-party plugins
3. **Manifest-declared API-key access is checked by the host**, but in-process plugin code is not otherwise constrained
4. **You are responsible for ensuring plugin licenses are compatible** with your intended use (commercial, educational, personal)
5. **Malicious plugins will be removed** from the official registry when reported

The Integrations tab lists bundled and installed plugins and, from v0.7.0, a store with a signed plugin list. A signature shows that a package is the one the maintainer checked; it is not a guarantee. Only install plugins you trust.

ZenQuant reserves the right to disable or remove any plugin that violates our terms of service, contains malware, or infringes on intellectual property rights.

## Name, logo and acceptable use

NullWave's source code is licensed under the MIT License (see [LICENSE](LICENSE)). The licence covers the code only.

- **Name and logo:** "NullWave" and the NullWave logo identify the original project by ZenQuant. A modified or redistributed version must use a different name and logo, so users can tell it apart from the original. Saying "based on NullWave" is welcome.
- **Acceptable use (a request, not a licence condition):** please do not use NullWave or its code for scams, phishing, fraud, collecting other people's data without consent, or anything illegal where you live.
