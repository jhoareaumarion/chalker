"""Keeps the fields of the GitHub Project in step with the issue labels (#454).

Kind, Area and Priority follow the labels; Status is set to Backlog or Ready while the work has not started.
Needs GH_TOKEN with the `project` scope (the repository secret PROJECT_TOKEN).
"""
import argparse
import json
import subprocess
import sys

KINDS = {"epic": "Epic", "story": "Story", "task": "Task", "bug": "Bug"}
PRIORITIES = {"priority:high": "High", "priority:medium": "Medium", "priority:low": "Low"}
# Statuses this script may set or replace: once the work has started, the Status is the developer's.
NOT_STARTED = (None, "Backlog", "Ready")


def wanted(labels):
    """The option each label-driven field should hold, None to clear it."""
    def first(found):
        return found[0] if found else None
    return {
        "Kind": first([KINDS[label] for label in labels if label in KINDS]),
        "Area": first([label.removeprefix("area:") for label in labels if label.startswith("area:")]),
        "Priority": first([PRIORITIES[label] for label in labels if label in PRIORITIES]),
    }


def status(labels, current):
    """The Status to set, or None to leave it as it is."""
    if current not in NOT_STARTED:
        return None
    target = "Ready" if "ready" in labels else "Backlog"
    return None if target == current else target


def graphql(query, **variables):
    args = ["gh", "api", "graphql", "-f", f"query={query}"]
    for name, value in variables.items():
        args += ["-F" if isinstance(value, int) else "-f", f"{name}={value}"]
    return json.loads(subprocess.run(args, check=True, capture_output=True, text=True).stdout)["data"]


def gh(*args):
    return json.loads(subprocess.run(["gh", *args], check=True, capture_output=True, text=True).stdout)


PROJECT = """query($owner: String!, $number: Int!) { user(login: $owner) { projectV2(number: $number) {
  id fields(first: 50) { nodes { ... on ProjectV2SingleSelectField { id name options { id name } } } } } } }"""
ADD = """mutation($project: ID!, $content: ID!) {
  addProjectV2ItemById(input: {projectId: $project, contentId: $content}) { item { id } } }"""
VALUES = """query($item: ID!) { node(id: $item) { ... on ProjectV2Item { fieldValues(first: 30) { nodes {
  ... on ProjectV2ItemFieldSingleSelectValue { name field { ... on ProjectV2SingleSelectField { name } } } } } } } }"""
SET = """mutation($project: ID!, $item: ID!, $field: ID!, $option: String!) {
  updateProjectV2ItemFieldValue(input: {projectId: $project, itemId: $item, fieldId: $field,
    value: {singleSelectOptionId: $option}}) { projectV2Item { id } } }"""
CLEAR = """mutation($project: ID!, $item: ID!, $field: ID!) {
  clearProjectV2ItemFieldValue(input: {projectId: $project, itemId: $item, fieldId: $field}) { projectV2Item { id } } }"""


def sync(repo, number, project, fields):
    issue = gh("api", f"repos/{repo}/issues/{number}")
    labels = [label["name"] for label in issue["labels"]]
    item = graphql(ADD, project=project, content=issue["node_id"])["addProjectV2ItemById"]["item"]["id"]
    current = {v["field"]["name"]: v["name"] for v in graphql(VALUES, item=item)["node"]["fieldValues"]["nodes"] if v}
    targets = wanted(labels)
    new_status = status(labels, current.get("Status"))
    if new_status:
        targets["Status"] = new_status
    for name, option in targets.items():
        field = fields.get(name)
        if field is None or current.get(name) == option:
            continue
        if option is None:
            graphql(CLEAR, project=project, item=item, field=field["id"])
            continue
        ids = {o["name"]: o["id"] for o in field["options"]}
        if option not in ids:
            print(f"::warning::#{number}: the project's {name} field has no option \"{option}\"; add it in the project settings.")
            continue
        graphql(SET, project=project, item=item, field=field["id"], option=ids[option])
    print(f"#{number}: {', '.join(f'{k}={v}' for k, v in targets.items())}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo", required=True)
    parser.add_argument("--owner", required=True)
    parser.add_argument("--project", type=int, required=True)
    parser.add_argument("--issue", type=int, help="one issue; without it, every open issue")
    args = parser.parse_args()
    data = graphql(PROJECT, owner=args.owner, number=args.project)["user"]["projectV2"]
    fields = {f["name"]: f for f in data["fields"]["nodes"] if f}
    numbers = [args.issue] if args.issue else [
        i["number"] for i in gh("api", "--paginate", f"repos/{args.repo}/issues?state=open&per_page=100")
        if "pull_request" not in i]
    for number in numbers:
        sync(args.repo, number, data["id"], fields)


if __name__ == "__main__":
    sys.exit(main())
