# Design approval registry

This file selects active design baselines. Design approval is separate from implementation verification and hardware authorization.

<!-- INSPIRE_MANAGED_START -->
| Screen | Active baseline | Layout | Functions | Data | Navigation |
| --- | --- | --- | --- | --- | --- |
| DM-SHELL | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM06-AUTO | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM05-PROGRAM | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM07-MANUAL | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM01-PRODUCTS | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM02-DRAWING | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM03-TOOL-SETUP | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM04-BEND-SEQ | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM08-SETTINGS | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM09-MACHINE | B01 | APPROVED | APPROVED | APPROVED | APPROVED |
| DM10-HELP | B01 | APPROVED | APPROVED | APPROVED | APPROVED |

<!-- INSPIRE_REGISTRY -->
```json
{
  "schema_version": "inspire-1",
  "authority": "APPROVALS.md",
  "screens": [
    {
      "screen_id": "DM-SHELL",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM-SHELL/B01/BASELINE.json",
        "sha256": "f7d4dc752e6af78c6cdf375b7e467e00e5a26d87d8dde81f36d38d3d31aa74ac"
      },
      "history": []
    },
    {
      "screen_id": "DM06-AUTO",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM06-AUTO/B01/BASELINE.json",
        "sha256": "da7082ffba06f3cc9200896ca521ee1646e0834381cffbdacb07c43b4c4649ef"
      },
      "history": []
    },
    {
      "screen_id": "DM05-PROGRAM",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM05-PROGRAM/B01/BASELINE.json",
        "sha256": "e8debb141e43dd17b5ee63b380a88849379982ea1c2adf57eb9923d35ba31870"
      },
      "history": []
    },
    {
      "screen_id": "DM07-MANUAL",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM07-MANUAL/B01/BASELINE.json",
        "sha256": "e0f5a2099be42ceb2a33e4cce2a2e11dcc50f547dd411b077fc2256b1bf50d8d"
      },
      "history": []
    },
    {
      "screen_id": "DM01-PRODUCTS",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM01-PRODUCTS/B01/BASELINE.json",
        "sha256": "eaff51e5e2d03c75ce30a109e1b6c838e70fdbdce3a84cdb5dda985df0b60654"
      },
      "history": []
    },
    {
      "screen_id": "DM02-DRAWING",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM02-DRAWING/B01/BASELINE.json",
        "sha256": "76607446fd0f059b6fa8f09e6819d9aadf6330045586735f3f7a5a3497c9e1a3"
      },
      "history": []
    },
    {
      "screen_id": "DM03-TOOL-SETUP",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM03-TOOL-SETUP/B01/BASELINE.json",
        "sha256": "26b351e53f9a467f1c2f091ba740a978c9475ef240d66503f0f3eca768f0bf29"
      },
      "history": []
    },
    {
      "screen_id": "DM04-BEND-SEQ",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM04-BEND-SEQ/B01/BASELINE.json",
        "sha256": "118e8b4fdd5e56d56d83ee04e8575ef3b2045c090b9223d622cdebde4daf0723"
      },
      "history": []
    },
    {
      "screen_id": "DM08-SETTINGS",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM08-SETTINGS/B01/BASELINE.json",
        "sha256": "3bf66bcb8444ba5277c80edad9729830c4ac5d82a0fdffe06eeb20081ea226a2"
      },
      "history": []
    },
    {
      "screen_id": "DM09-MACHINE",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM09-MACHINE/B01/BASELINE.json",
        "sha256": "128f114a8ce9e38fb8da0d414894999dec530d0a3c572cd6d0afb1c657c2bae6"
      },
      "history": []
    },
    {
      "screen_id": "DM10-HELP",
      "statuses": {
        "layout": "APPROVED",
        "functions": "APPROVED",
        "data": "APPROVED",
        "navigation": "APPROVED",
        "children": "NOT_REVIEWED",
        "acceptance": "APPROVED"
      },
      "active": {
        "baseline_id": "B01",
        "path": "approved/DM10-HELP/B01/BASELINE.json",
        "sha256": "6516ce546292652ce8b929b4c58e894ed8cdfe5ffb6d307f008db4ea424ead24"
      },
      "history": []
    }
  ]
}
```
<!-- INSPIRE_MANAGED_END -->
