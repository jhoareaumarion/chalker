/** The skillsets, each with its colour: « Tirage », « Poussée et anneaux », « Inversion », « Gainage »… */
export type Skillset = "pulling" | "pushing" | "inversion" | "core" | "legs" | "rope" | "cardio";

/** Gives its colour to what is inside. */
export const skillsetClass = (skillset: Skillset | undefined) => skillset && `family-${skillset}`;
