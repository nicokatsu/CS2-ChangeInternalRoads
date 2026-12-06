import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { ModuleRegistryExtend } from "cs2/modding";
import { Children, cloneElement, isValidElement, ReactElement, ReactNode } from "react";
import english from "../../../Locales/en-US.json";
import internalRoadsIcon from "../imgs/internal-roads.svg";
import { VanillaComponentResolver } from "./VanillaComponentResolver";

type ExtendableComponentResult = {
    props?: {
        children?: ReactNode;
    };
} & ReactElement;

const group = "changeInternalRoads";
const titleKey = "ChangeInternalRoads.INTERNAL_ROADS";
const tooltipKey = "ChangeInternalRoads.INTERNAL_ROADS_TOOLTIP";
const internalRoadsEnabled$ = bindValue<boolean>(group, "internalRoadsEnabled", false);
const showInternalRoadsToggle$ = bindValue<boolean>(group, "showInternalRoadsToggle", false);

const withAppendedToolSection = (result: ExtendableComponentResult, section: JSX.Element) => {
    if (!isValidElement(result)) {
        return result;
    }

    const nextChildren = [...Children.toArray(result.props?.children), section];
    return cloneElement(result, {
        ...result.props,
        children: nextChildren,
    });
};

const InternalRoadsToolSection = () => {
    const vanilla = VanillaComponentResolver.instance;
    const Section = vanilla?.Section;
    const ToolButton = vanilla?.ToolButton;
    const toolButtonTheme = vanilla?.ToolButtonTheme;
    const focusDisabled = vanilla?.FOCUS_DISABLED;
    const enabled = useValue(internalRoadsEnabled$);
    const show = useValue(showInternalRoadsToggle$);
    const { translate } = useLocalization();

    if (!show || !Section || !ToolButton) {
        return null;
    }

    return (
        <Section title={translate(titleKey, english[titleKey])}>
            <ToolButton
                src={internalRoadsIcon}
                selected={enabled}
                focusKey={focusDisabled}
                className={toolButtonTheme?.ToolButton}
                tooltip={translate(tooltipKey, english[tooltipKey])}
                onSelect={() => trigger(group, "setInternalRoadsEnabled", !enabled)}
            />
        </Section>
    );
};

export const InternalRoadsMouseToolOptions: ModuleRegistryExtend = (Component: any) => {
    return (props) => {
        const result = Component(props) as ExtendableComponentResult;
        return withAppendedToolSection(result, <InternalRoadsToolSection />);
    };
};
