const storageKey = "children.pending-submission.v1";

export function load() {
    const serialized = sessionStorage.getItem(storageKey);
    return serialized === null ? null : JSON.parse(serialized);
}

export function save(submission) {
    sessionStorage.setItem(storageKey, JSON.stringify(submission));
}

export function clear() {
    sessionStorage.removeItem(storageKey);
}
