import type { LayoutServerLoad } from "./$types";
import { getFacilityRoles } from "#lib/server/auth/roles.js";

// Publish the signed-in user's facility roles for the public facility info page,
// where managers get an entry point into the admin shell.
export const load: LayoutServerLoad = async ({ cookies, locals, params }) => {
	let roles: string[] = [];
	if (locals.user && params.id) {
		roles = await getFacilityRoles(cookies, Number(params.id));
	}
	return { user: locals.user, roles };
};
