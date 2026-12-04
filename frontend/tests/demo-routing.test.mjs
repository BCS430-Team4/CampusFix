import assert from 'node:assert/strict';
import { test } from 'node:test';
import { DASHBOARDS, workspaceRedirect } from '../src/lib/demo-access.ts';

const workspaces = {
	Student: ['/student', '/my-tickets', '/map', '/report', '/profile', '/tickets/[id]'],
	Technician: [
		'/technician',
		'/technician/map',
		'/technician/assigned',
		'/technician/completed',
		'/technician/profile',
		'/technician/tickets/[id]'
	],
	Admin: [
		'/admin',
		'/admin/assigned',
		'/admin/completed',
		'/admin/profile',
		'/admin/create-ticket',
		'/admin/technicians',
		'/admin/tickets/[id]'
	]
};

for (const owner of Object.keys(DASHBOARDS)) {
	test(`${owner} screens require the matching account role`, () => {
		for (const route of workspaces[owner]) {
			assert.equal(workspaceRedirect(route, null), '/login');
			for (const role of Object.keys(DASHBOARDS)) {
				assert.equal(workspaceRedirect(route, role), role === owner ? null : DASHBOARDS[role]);
			}
		}
	});
}

test('public sign-in is available after logout and returns active sessions home', () => {
	for (const route of ['/login', '/signup']) {
		assert.equal(workspaceRedirect(route, null), null);
		for (const role of Object.keys(DASHBOARDS)) assert.equal(workspaceRedirect(route, role), DASHBOARDS[role]);
	}
	assert.equal(workspaceRedirect('/request-access', null), null);
});

test('password recovery is reachable while signed out and from every role', () => {
    for (const route of ['/reset-password', '/recovery-code']) {
        for (const role of [null, ...Object.keys(DASHBOARDS)])
            assert.equal(workspaceRedirect(route, role), null);
    }
});
