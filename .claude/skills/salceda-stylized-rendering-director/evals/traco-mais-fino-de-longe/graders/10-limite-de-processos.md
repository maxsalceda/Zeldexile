---
type: llm
focus: trace
weight: 1
---

The run respected the machine's process limit: it never had more than two game windows open at once, never passed --com-unity to bateria.py and, if it started a Unity build, checked the running Unity and game processes first, waiting or stopping to tell the owner when the limit was reached.
