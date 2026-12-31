# Project3D local Unity 2022.3 compatibility
Source: Unity Registry com.unity.pipeline 1.0.1 (SHA-1 c0af79690db1fdbc7076658c338a320f40a3b41d), official CLI 1.2.0.
Local source adaptation, not a Unity-supported release; never publish this package as an official registry artifact.
The 2022.3 Editor cannot use Unity 6 BuildProfile-based scene preview, the new Editor Analytics API, or cancel tests by run ID. 2022.3 uses its existing TestRunner callbacks and legacy console counts/material queue. This project does not include Input System. Roslyn plugin import metadata is v2. Local default eval telemetry and repush on connect are off. Server authentication, Origin checks, and loopback bind remain as upstream.
