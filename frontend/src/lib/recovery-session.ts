// Holds the signup code only until the recovery screen mounts.
let pendingCode = '';
export function savePendingRecoveryCode(code: string) { pendingCode = code; }
export function takePendingRecoveryCode(): string {
    const code = pendingCode;
    pendingCode = '';
    return code;
}
