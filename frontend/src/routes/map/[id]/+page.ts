import { CampusFixAPI } from '$lib/api';
import type { PageLoad } from './$types';

export const load: PageLoad = async ({ params, parent }) => {
	await parent();
	return { report: await CampusFixAPI.getCampusReport(params.id) };
};
